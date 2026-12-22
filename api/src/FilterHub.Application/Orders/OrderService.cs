using FilterHub.Application.Abstractions;
using FilterHub.Application.Catalogue;
using FilterHub.Application.Common;
using FilterHub.Application.Settings;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;

namespace FilterHub.Application.Orders;

public sealed class OrderService(
    IOrderRepository orders,
    IProductRepository products,
    ISettingRepository settings,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IOrderService
{
    public async Task<OrderCreatedDto> CreateAsync(CreateOrderRequest request, CancellationToken ct)
    {
        // Everything inside commits together: a rejected line also gives back the stock taken for the lines before it.
        var order = await unitOfWork.InTransactionAsync(async token =>
        {
            var now = clock.GetUtcNow();
            var order = new Order
            {
                CustomerName = request.CustomerName.Trim(),
                Phone = request.Phone.Trim(),
                Address = request.Address.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                CreatedAt = now,
                Items = await TakeItemsAsync(request, now, token),
            };
            order.Total = order.Items.Sum(i => i.UnitPrice * i.Quantity);

            // Last, because it makes other checkouts wait until this one commits.
            var prefix = OrderNumbers.Prefix(now);
            order.Number = OrderNumbers.Next(prefix, await orders.LockLastNumberAsync(prefix, token));

            orders.Add(order);
            await unitOfWork.SaveChangesAsync(token);
            return order;
        }, ct);

        var storeNumber = await settings.GetAsync(Setting.WhatsAppNumber, ct);
        var url = storeNumber is null ? null : WhatsAppLink.Build(storeNumber, order, request.Language);
        return new OrderCreatedDto(order.Number, order.Total, url);
    }

    public Task<PagedResult<OrderDto>> SearchAsync(OrderListQuery query, CancellationToken ct) => orders.SearchAsync(query, ct);

    public Task<OrderDto> ChangeStatusAsync(int id, OrderStatus status, CancellationToken ct) =>
        unitOfWork.InTransactionAsync(async token =>
        {
            var order = await orders.GetByIdAsync(id, token) ?? throw new NotFoundException($"Order {id} was not found.");
            if (!order.CanMoveTo(status))
            {
                throw new ConflictException($"An order that is {order.Status} cannot become {status}.");
            }

            order.Status = status;
            if (status == OrderStatus.Cancelled)
            {
                foreach (var item in order.Items.OrderBy(i => i.ProductId))
                {
                    await products.ReturnStockAsync(item.ProductId, item.Quantity, token);
                }
            }

            await unitOfWork.SaveChangesAsync(token);
            return OrderDto.From(order);
        }, ct);

    /// <summary>Prices every line with the current server price and takes its stock, or reports all lines that fail.</summary>
    private async Task<List<OrderItem>> TakeItemsAsync(CreateOrderRequest request, DateTimeOffset now, CancellationToken ct)
    {
        var catalogue = (await products.ListByIdsAsync([.. request.Items.Select(i => i.ProductId)], ct)).ToDictionary(p => p.Id);
        var items = new List<OrderItem>();
        var rejected = new List<RejectedOrderLine>();

        // Always in id order: two checkouts with the same products then lock the rows in the same order and cannot deadlock.
        foreach (var line in request.Items.OrderBy(i => i.ProductId))
        {
            if (!catalogue.TryGetValue(line.ProductId, out var product) || !product.IsActive)
            {
                rejected.Add(new RejectedOrderLine(line.ProductId, "unavailable", 0));
            }
            else if (!await products.TryTakeStockAsync(line.ProductId, line.Quantity, ct))
            {
                rejected.Add(new RejectedOrderLine(line.ProductId, "insufficient_stock", product.Stock));
            }
            else
            {
                items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = request.Language == Languages.English ? product.NameEn : product.NameAr,
                    Quantity = line.Quantity,
                    UnitPrice = product.CurrentPrice(now),
                });
            }
        }

        return rejected.Count == 0 ? items : throw new OrderRejectedException(rejected);
    }
}
