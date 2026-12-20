using FilterHub.Domain.Enums;

namespace FilterHub.Domain.Entities;

public class Order
{
    public int Id { get; set; }

    /// <summary>Human-readable unique number, e.g. AQ-20261220-0001.</summary>
    public string Number { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public decimal Total { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.New;
    public DateTimeOffset CreatedAt { get; set; }

    public List<OrderItem> Items { get; set; } = [];
}
