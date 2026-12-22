using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FilterHub.Application.Common;
using FilterHub.Application.Orders;
using FilterHub.Application.Settings;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using FilterHub.Infrastructure.Persistence;
using FilterHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace FilterHub.IntegrationTests.Orders;

public class OrderTests(ApiFactory factory) : IntegrationTest(factory)
{
    private readonly Product _plain = Data.Product(Data.Category(), "plain", 100m, stock: 5);
    private Product _offer = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        _offer = Data.Product(_plain.Category, "offer", 50m, stock: 5);
        (_offer.OfferPrice, _offer.OfferEndsAt) = (30.25m, DateTimeOffset.UtcNow.AddHours(1));
        await SaveAsync(_plain, _offer, new Setting { Key = Setting.WhatsAppNumber, Value = "12025550123" });
    }

    private static CreateOrderRequest Request(params OrderLineRequest[] lines) => new("Sara", "+12025550100", "Street 1", lines, Language: "en");

    private Task<HttpResponseMessage> OrderAsync(params OrderLineRequest[] lines) =>
        CreateClient().PostAsJsonAsync("/api/orders", Request(lines), Json.Options, Ct);

    private async Task<int> StockAsync(Product product)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Products.Where(p => p.Id == product.Id).Select(p => p.Stock).SingleAsync(Ct);
    }

    private static async Task<PagedResult<OrderDto>> ListAsync(HttpClient client, string query = "") =>
        await ReadAsync<PagedResult<OrderDto>>(await client.GetAsync($"/api/admin/orders{query}", Ct));

    [Fact]
    public async Task An_order_is_priced_stored_and_linked_to_whatsapp()
    {
        var response = await OrderAsync(new(_plain.Id, 1), new(_offer.Id, 2));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await ReadAsync<OrderCreatedDto>(response);
        created.Total.ShouldBe(160.50m);
        created.Number.ShouldMatch("^FH-[0-9]{8}-0001$");
        created.WhatsAppUrl!.ShouldStartWith("https://wa.me/12025550123?text=");
        Uri.UnescapeDataString(created.WhatsAppUrl!).ShouldContain("- Product offer × 2 = 60.50");

        var order = (await ListAsync(await ClientForAsync(UserRole.Editor))).Items.ShouldHaveSingleItem();
        (order.Number, order.Total, order.Status).ShouldBe((created.Number, 160.50m, OrderStatus.New));
        order.Items.ShouldBe([new(_plain.Id, "Product plain", 1, 100m), new(_offer.Id, "Product offer", 2, 30.25m)]);
        (await StockAsync(_plain)).ShouldBe(4);
        (await StockAsync(_offer)).ShouldBe(3);
    }

    [Fact]
    public async Task A_client_cannot_send_its_own_price()
    {
        var body = $$"""{"customerName":"Sara","phone":"+12025550100","address":"x","items":[{"productId":{{_plain.Id}},"quantity":1,"unitPrice":0.01}]}""";
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        (await CreateClient().PostAsync("/api/orders", content, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_rejected_order_lists_the_lines_and_changes_nothing()
    {
        var response = await OrderAsync(new(_plain.Id, 1), new(_offer.Id, 6), new(999_999, 1));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await ReadAsync<ProblemDetails>(response);
        ((JsonElement)problem.Extensions["lines"]!).Deserialize<List<RejectedOrderLine>>(Json.Options)
            .ShouldBe([new(_offer.Id, "insufficient_stock", 5), new(999_999, "unavailable", 0)]);
        (await StockAsync(_plain)).ShouldBe(5); // taken first, then rolled back
        (await ListAsync(await ClientForAsync(UserRole.Admin))).Total.ShouldBe(0);
    }

    [Fact]
    public async Task Invalid_orders_return_400_with_the_json_path()
    {
        var response = await OrderAsync(new OrderLineRequest(_plain.Id, 0));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadAsync<ValidationProblemDetails>(response)).Errors.ShouldContainKey("items[0].quantity");
    }

    [Fact]
    public async Task Simultaneous_orders_never_oversell_and_get_unique_numbers()
    {
        // 12 customers at once, 5 in stock. Both products in opposite order, to provoke deadlocks.
        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => i % 2 == 0
            ? OrderAsync(new(_plain.Id, 1), new(_offer.Id, 1))
            : OrderAsync(new(_offer.Id, 1), new(_plain.Id, 1))));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(5);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(7);
        (await StockAsync(_plain)).ShouldBe(0);
        var orders = await ListAsync(await ClientForAsync(UserRole.Admin));
        orders.Items.Select(o => o.Number[^4..]).Order().ShouldBe(["0001", "0002", "0003", "0004", "0005"]);
    }

    [Fact]
    public async Task Editor_filters_and_moves_orders_and_cancelling_returns_stock()
    {
        await OrderAsync(new OrderLineRequest(_plain.Id, 2));
        await OrderAsync(new OrderLineRequest(_offer.Id, 1));
        var editor = await ClientForAsync(UserRole.Editor);
        var first = (await ListAsync(editor)).Items.Single(o => o.Items[0].ProductId == _plain.Id);
        var url = $"/api/admin/orders/{first.Id}/status";

        (await editor.PatchAsJsonAsync(url, new UpdateOrderStatusRequest(OrderStatus.Delivered), Json.Options, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync<OrderDto>(await editor.PatchAsJsonAsync(url, new UpdateOrderStatusRequest(OrderStatus.Confirmed), Json.Options, Ct)))
            .Status.ShouldBe(OrderStatus.Confirmed);

        (await ListAsync(editor, "?status=Confirmed")).Items.ShouldHaveSingleItem().Id.ShouldBe(first.Id);
        var page = await ListAsync(editor, "?pageSize=1&page=2");
        (page.Total, page.Items.Single().Id).ShouldBe((2, first.Id)); // newest first
        (await editor.GetAsync("/api/admin/orders?status=Lost", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Two people press Cancel at the same moment: one wins, the stock comes back once.
        var cancels = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            editor.PatchAsJsonAsync(url, new UpdateOrderStatusRequest(OrderStatus.Cancelled), Json.Options, Ct)));
        cancels.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await StockAsync(_plain)).ShouldBe(5);
        (await editor.PatchAsJsonAsync("/api/admin/orders/999999/status", new UpdateOrderStatusRequest(OrderStatus.Confirmed), Json.Options, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Admin_changes_the_whatsapp_number()
    {
        var admin = await ClientForAsync(UserRole.Admin);

        (await admin.PutAsJsonAsync("/api/admin/settings", new UpdateSettingsRequest("447700900123"), Json.Options, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.PutAsJsonAsync("/api/admin/settings", new UpdateSettingsRequest("not a number"), Json.Options, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await ReadAsync<SettingsDto>(await admin.GetAsync("/api/admin/settings", Ct))).WhatsAppNumber.ShouldBe("447700900123");
        (await ReadAsync<OrderCreatedDto>(await OrderAsync(new OrderLineRequest(_plain.Id, 1)))).WhatsAppUrl!.ShouldStartWith("https://wa.me/447700900123?");
    }
}
