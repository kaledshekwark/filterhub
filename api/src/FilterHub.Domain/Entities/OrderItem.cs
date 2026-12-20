namespace FilterHub.Domain.Entities;

/// <summary>
/// A line of an order. ProductName and UnitPrice are copied at order time so later
/// catalogue changes never rewrite past orders.
/// </summary>
public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
