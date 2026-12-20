using FilterHub.Application.Common;
using FilterHub.Application.Orders;
using FilterHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FilterHub.Infrastructure.Persistence.Repositories;

public class OrderRepository(AppDbContext db) : IOrderRepository
{
    public async Task<string?> LockLastNumberAsync(string prefix, CancellationToken ct)
    {
        // An application lock is a named mutex inside SQL Server; it is released when the transaction ends.
        // The unique index on Number would also stop duplicates, but by failing a customer's checkout.
        await db.Database.ExecuteSqlAsync($"""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = 'FilterHub.OrderNumber', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            IF @result < 0 THROW 50000, 'Could not lock the order number.', 1;
            """, ct);

        return await db.Orders
            .Where(o => o.Number.StartsWith(prefix))
            .OrderByDescending(o => o.Number.Length).ThenByDescending(o => o.Number) // 10000 comes after 9999
            .Select(o => o.Number)
            .FirstOrDefaultAsync(ct);
    }

    public Task<Order?> GetByIdAsync(int id, CancellationToken ct) =>
        db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<PagedResult<OrderDto>> SearchAsync(OrderListQuery query, CancellationToken ct)
    {
        var orders = db.Orders.AsNoTracking();
        if (query.Status is { } status)
        {
            orders = orders.Where(o => o.Status == status);
        }

        var total = await orders.CountAsync(ct);
        var items = await orders
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(o => new OrderDto(
                o.Id, o.Number, o.CustomerName, o.Phone, o.Address, o.Notes, o.Total, o.Status, o.CreatedAt,
                o.Items.OrderBy(i => i.Id).Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.Quantity, i.UnitPrice)).ToList()))
            .ToListAsync(ct);
        return new PagedResult<OrderDto>(items, total, query.Page, query.PageSize);
    }

    public void Add(Order order) => db.Orders.Add(order);
}
