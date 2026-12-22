using FilterHub.Application.Common;
using FilterHub.Application.Orders;
using FilterHub.Application.Settings;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;
using FilterHub.UnitTests.Fakes;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace FilterHub.UnitTests.Orders;

public class OrderServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly InMemoryShop _shop = new();
    private readonly OrderService _sut;

    public OrderServiceTests()
    {
        _sut = new OrderService(_shop, _shop, _shop, _shop, _clock);
        _shop.Settings[Setting.WhatsAppNumber] = "12025550123";
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Product AddProduct(decimal price, int stock = 10)
    {
        var id = _shop.Products.Count + 1;
        var product = new Product { Id = id, NameAr = $"فلتر {id}", NameEn = $"Filter {id}", Slug = $"filter-{id}", Price = price, Stock = stock };
        _shop.Products.Add(product);
        return product;
    }

    private static CreateOrderRequest Request(params OrderLineRequest[] lines) => new(" Sara ", "+1 202-555-0100", "Street 1", lines, "  ", "en");

    [Fact]
    public async Task The_total_uses_server_prices_and_quantities()
    {
        AddProduct(10.50m);
        AddProduct(99.99m);

        var result = await _sut.CreateAsync(Request(new(2, 1), new(1, 3)), Ct);

        result.Total.ShouldBe(131.49m);
        result.Number.ShouldBe("FH-20261220-0001");
        var order = _shop.Orders.ShouldHaveSingleItem();
        order.ShouldSatisfyAllConditions(
            o => o.CustomerName.ShouldBe("Sara"), o => o.Notes.ShouldBeNull(),
            o => o.Status.ShouldBe(OrderStatus.New), o => o.CreatedAt.ShouldBe(_clock.GetUtcNow()));
        order.Items.Select(i => (i.ProductName, i.Quantity, i.UnitPrice)).ShouldBe([("Filter 1", 3, 10.50m), ("Filter 2", 1, 99.99m)]);
        _shop.Products.Select(p => p.Stock).ShouldBe([7, 9]);
    }

    [Theory]
    [InlineData(1, 160)] // running: 2 x 80
    [InlineData(0, 200)] // just ended
    [InlineData(-60, 200)] // expired
    public async Task Expired_offers_are_charged_at_the_list_price(int minutesLeft, int expectedTotal)
    {
        var product = AddProduct(100m);
        (product.OfferPrice, product.OfferEndsAt) = (80m, _clock.GetUtcNow().AddMinutes(minutesLeft));

        (await _sut.CreateAsync(Request(new OrderLineRequest(1, 2)), Ct)).Total.ShouldBe(expectedTotal);
    }

    [Fact]
    public async Task Every_line_that_cannot_be_ordered_is_reported()
    {
        AddProduct(10m, stock: 2);
        AddProduct(10m).IsActive = false;
        AddProduct(10m);

        var error = await Should.ThrowAsync<OrderRejectedException>(() => _sut.CreateAsync(Request(new(1, 3), new(2, 1), new(3, 1), new(99, 1)), Ct));

        error.Lines.ShouldBe([new(1, "insufficient_stock", 2), new(2, "unavailable", 0), new(99, "unavailable", 0)]);
        _shop.Orders.ShouldBeEmpty();
    }

    [Fact]
    public async Task Numbers_count_up_and_restart_each_day()
    {
        AddProduct(10m);
        var numbers = new List<string>();
        foreach (var wait in new[] { 0, 1, 24 })
        {
            _clock.Advance(TimeSpan.FromHours(wait));
            numbers.Add((await _sut.CreateAsync(Request(new OrderLineRequest(1, 1)), Ct)).Number);
        }

        numbers.ShouldBe(["FH-20261220-0001", "FH-20261220-0002", "FH-20261221-0001"]);
        OrderNumbers.Next("FH-20261220-", "FH-20261220-9999").ShouldBe("FH-20261220-10000");
    }

    [Fact]
    public async Task The_whatsapp_link_contains_the_order_in_the_customers_language()
    {
        AddProduct(10m);

        var english = await _sut.CreateAsync(Request(new OrderLineRequest(1, 2)) with { Notes = "Call & ring?" }, Ct);
        var arabic = await _sut.CreateAsync(Request(new OrderLineRequest(1, 1)) with { Language = "ar" }, Ct);

        english.WhatsAppUrl!.ShouldStartWith("https://wa.me/12025550123?text=");
        new Uri(english.WhatsAppUrl!).Query.Count(c => c is '&' or '?').ShouldBe(1); // the customer's & and ? are encoded
        Uri.UnescapeDataString(english.WhatsAppUrl!.Split("text=")[1]).ShouldBe(
            "New order from FilterHub\nFH-20261220-0001\n\n- Filter 1 × 2 = 20.00 SYP\nTotal: 20.00 SYP\n\nName: Sara\nPhone: +1 202-555-0100\nAddress: Street 1\nNotes: Call & ring?");
        Uri.UnescapeDataString(arabic.WhatsAppUrl!).ShouldContain("- فلتر 1 × 1 = 10.00 ل.س\nالإجمالي: 10.00 ل.س");
        _shop.Orders[1].Items[0].ProductName.ShouldBe("فلتر 1");
    }

    [Fact]
    public async Task Without_a_store_number_the_order_is_saved_without_a_link()
    {
        AddProduct(10m);
        _shop.Settings.Clear();

        (await _sut.CreateAsync(Request(new OrderLineRequest(1, 1)), Ct)).WhatsAppUrl.ShouldBeNull();
        _shop.Orders.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Cancelling_returns_the_stock_once()
    {
        AddProduct(10m, stock: 5);
        await _sut.CreateAsync(Request(new OrderLineRequest(1, 3)), Ct);

        (await _sut.ChangeStatusAsync(1, OrderStatus.Cancelled, Ct)).Status.ShouldBe(OrderStatus.Cancelled);
        await Should.ThrowAsync<ConflictException>(() => _sut.ChangeStatusAsync(1, OrderStatus.Cancelled, Ct));

        _shop.Products[0].Stock.ShouldBe(5);
        await Should.ThrowAsync<NotFoundException>(() => _sut.ChangeStatusAsync(99, OrderStatus.Confirmed, Ct));
    }

    [Theory]
    [InlineData(OrderStatus.New, "Confirmed,Cancelled")]
    [InlineData(OrderStatus.Confirmed, "Delivered,Cancelled")]
    [InlineData(OrderStatus.Delivered, "")]
    [InlineData(OrderStatus.Cancelled, "")]
    public void Orders_only_move_forward(OrderStatus from, string allowed) =>
        string.Join(',', Enum.GetValues<OrderStatus>().Where(new Order { Status = from }.CanMoveTo)).ShouldBe(allowed);

    [Fact]
    public async Task Settings_are_read_and_replaced()
    {
        var service = new SettingsService(_shop, _shop);

        (await service.UpdateAsync(new UpdateSettingsRequest("447700900123"), Ct)).WhatsAppNumber.ShouldBe("447700900123");
        (await service.GetAsync(Ct)).WhatsAppNumber.ShouldBe("447700900123");
    }
}
