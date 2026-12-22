using FilterHub.Domain.Enums;

namespace FilterHub.Domain.Entities;

public class Order
{
    public int Id { get; set; }

    /// <summary>Human-readable unique number, e.g. FH-20261220-0001.</summary>
    public string Number { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public decimal Total { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.New;
    public DateTimeOffset CreatedAt { get; set; }

    public List<OrderItem> Items { get; set; } = [];

    /// <summary>New, Confirmed, Delivered in that order; Cancelled is possible until delivery. Delivered and Cancelled are final.</summary>
    public bool CanMoveTo(OrderStatus next) => (Status, next) is
        (OrderStatus.New, OrderStatus.Confirmed or OrderStatus.Cancelled) or
        (OrderStatus.Confirmed, OrderStatus.Delivered or OrderStatus.Cancelled);
}
