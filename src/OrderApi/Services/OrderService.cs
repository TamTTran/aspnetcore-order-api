using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;

namespace OrderApi.Services;

public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message) { }
}

public interface IOrderService
{
    Task<OrderDto?> GetAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<OrderDto>> ListAsync(int? customerId, int page, int pageSize, CancellationToken ct = default);
    Task<OrderDto> CreateAsync(CreateOrderRequest request, CancellationToken ct = default);
    Task<OrderDto> ConfirmAsync(int id, CancellationToken ct = default);
    Task<OrderDto> CancelAsync(int id, CancellationToken ct = default);
}

public class OrderService : IOrderService
{
    private readonly AppDbContext _db;
    private readonly ILogger<OrderService> _log;

    public OrderService(AppDbContext db, ILogger<OrderService> log)
    {
        _db = db;
        _log = log;
    }

    public async Task<OrderDto?> GetAsync(int id, CancellationToken ct = default)
    {
        var order = await Query().FirstOrDefaultAsync(o => o.Id == id, ct);
        return order is null ? null : ToDto(order);
    }

    public async Task<IReadOnlyList<OrderDto>> ListAsync(int? customerId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = Query();
        if (customerId.HasValue) q = q.Where(o => o.CustomerId == customerId.Value);

        var orders = await q.OrderByDescending(o => o.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return orders.Select(ToDto).ToList();
    }

    public async Task<OrderDto> CreateAsync(CreateOrderRequest request, CancellationToken ct = default)
    {
        var customer = await _db.Customers.FindAsync(new object[] { request.CustomerId }, ct)
            ?? throw new BusinessRuleException($"Customer {request.CustomerId} not found.");

        var productIds = request.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = await _db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        var missing = productIds.Where(id => !products.ContainsKey(id)).ToList();
        if (missing.Count > 0)
            throw new BusinessRuleException($"Unknown product id(s): {string.Join(", ", missing)}.");

        var order = new Order
        {
            CustomerId = customer.Id,
            Lines = request.Lines.Select(l => new OrderLine
            {
                ProductId = l.ProductId,
                Quantity = l.Quantity,
                UnitPrice = products[l.ProductId].UnitPrice // price is taken from the server, never from the client
            }).ToList()
        };

        // Receivables control: open (confirmed, not yet invoiced) orders + this order must stay within the credit limit
        var openExposure = await _db.Orders
            .Where(o => o.CustomerId == customer.Id && o.Status == OrderStatus.Confirmed)
            .SelectMany(o => o.Lines)
            .SumAsync(l => (decimal?)l.Quantity * l.UnitPrice, ct) ?? 0m;

        if (openExposure + order.Total > customer.CreditLimit)
            throw new BusinessRuleException(
                $"Credit limit exceeded: open {openExposure:0.00} + new {order.Total:0.00} > limit {customer.CreditLimit:0.00}.");

        _db.Orders.Add(order);
        await _db.SaveChangesAsync(ct);
        _log.LogInformation("Order {OrderId} created for customer {CustomerId}, total {Total}", order.Id, customer.Id, order.Total);

        return (await GetAsync(order.Id, ct))!;
    }

    public Task<OrderDto> ConfirmAsync(int id, CancellationToken ct = default) =>
        ChangeStatusAsync(id, OrderStatus.Draft, OrderStatus.Confirmed, ct);

    public async Task<OrderDto> CancelAsync(int id, CancellationToken ct = default)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new KeyNotFoundException($"Order {id} not found.");
        if (order.Status == OrderStatus.Invoiced)
            throw new BusinessRuleException("Invoiced orders cannot be cancelled.");
        order.Status = OrderStatus.Cancelled;
        await _db.SaveChangesAsync(ct);
        return (await GetAsync(id, ct))!;
    }

    private async Task<OrderDto> ChangeStatusAsync(int id, OrderStatus from, OrderStatus to, CancellationToken ct)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new KeyNotFoundException($"Order {id} not found.");
        if (order.Status != from)
            throw new BusinessRuleException($"Order {id} is {order.Status}, expected {from}.");
        order.Status = to;
        await _db.SaveChangesAsync(ct);
        return (await GetAsync(id, ct))!;
    }

    private IQueryable<Order> Query() =>
        _db.Orders.AsNoTracking().Include(o => o.Lines).ThenInclude(l => l.Product);

    private static OrderDto ToDto(Order o) => new(
        o.Id, o.CustomerId, o.Status, o.CreatedAtUtc, o.Total,
        o.Lines.Select(l => new OrderLineDto(l.ProductId, l.Product?.Sku ?? "", l.Quantity, l.UnitPrice, l.Quantity * l.UnitPrice)).ToList());
}
