using FilterHub.Application.Common;
using FilterHub.Domain.Entities;
using FilterHub.Domain.Enums;

namespace FilterHub.Application.Orders;

public sealed record OrderLineRequest(int ProductId, int Quantity);

/// <summary>
/// A checkout. Prices are never part of it: the server reads them. Language (ar or en) picks the product names
/// stored on the order and the language of the WhatsApp message.
/// </summary>
public sealed record CreateOrderRequest(
    string CustomerName,
    string Phone,
    string Address,
    IReadOnlyList<OrderLineRequest> Items,
    string? Notes = null,
    string Language = Languages.Arabic);

/// <summary>WhatsAppUrl opens a ready message to the store; it is null when no WhatsApp number is configured.</summary>
public sealed record OrderCreatedDto(string Number, decimal Total, string? WhatsAppUrl);

public sealed record OrderItemDto(int ProductId, string ProductName, int Quantity, decimal UnitPrice);

public sealed record OrderDto(
    int Id,
    string Number,
    string CustomerName,
    string Phone,
    string Address,
    string? Notes,
    decimal Total,
    OrderStatus Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderItemDto> Items)
{
    public static OrderDto From(Order o) => new(
        o.Id, o.Number, o.CustomerName, o.Phone, o.Address, o.Notes, o.Total, o.Status, o.CreatedAt,
        [.. o.Items.Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.Quantity, i.UnitPrice))]);
}

public sealed class OrderListQuery : PagedQuery
{
    public OrderStatus? Status { get; set; }
}

public sealed record UpdateOrderStatusRequest(OrderStatus? Status);

/// <summary>Why a line cannot be ordered. Reason is "unavailable" or "insufficient_stock", so the client can translate it.</summary>
public sealed record RejectedOrderLine(int ProductId, string Reason, int Available);

public sealed class OrderRejectedException(IReadOnlyList<RejectedOrderLine> lines)
    : AppException("Some products are no longer available in the requested quantity.")
{
    public IReadOnlyList<RejectedOrderLine> Lines { get; } = lines;
}

public interface IOrderRepository
{
    /// <summary>
    /// The highest order number with this prefix, or null. Holds a lock until the transaction ends,
    /// so two orders can never read the same last number.
    /// </summary>
    Task<string?> LockLastNumberAsync(string prefix, CancellationToken ct);

    /// <summary>An order with its items, tracked for editing.</summary>
    Task<Order?> GetByIdAsync(int id, CancellationToken ct);
    Task<PagedResult<OrderDto>> SearchAsync(OrderListQuery query, CancellationToken ct);
    void Add(Order order);
}

public interface IOrderService
{
    Task<OrderCreatedDto> CreateAsync(CreateOrderRequest request, CancellationToken ct);
    Task<PagedResult<OrderDto>> SearchAsync(OrderListQuery query, CancellationToken ct);
    Task<OrderDto> ChangeStatusAsync(int id, OrderStatus status, CancellationToken ct);
}
