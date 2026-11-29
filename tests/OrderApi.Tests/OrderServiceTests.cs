using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services;
using Xunit;

namespace OrderApi.Tests;

public class OrderServiceTests
{
    private static (AppDbContext db, OrderService svc) Create()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        db.Database.EnsureCreated(); // applies seed data
        return (db, new OrderService(db, NullLogger<OrderService>.Instance));
    }

    [Fact]
    public async Task Create_uses_catalogue_price_and_calculates_total()
    {
        var (_, svc) = Create();

        var order = await svc.CreateAsync(new CreateOrderRequest(1, new() { new(1, 2), new(3, 4) }));

        Assert.Equal(OrderStatus.Draft, order.Status);
        Assert.Equal(2 * 18.50m + 4 * 9.75m, order.Total);
        Assert.All(order.Lines, l => Assert.False(string.IsNullOrEmpty(l.Sku)));
    }

    [Fact]
    public async Task Create_rejects_unknown_product()
    {
        var (_, svc) = Create();

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            svc.CreateAsync(new CreateOrderRequest(1, new() { new(999, 1) })));

        Assert.Contains("999", ex.Message);
    }

    [Fact]
    public async Task Create_enforces_credit_limit_against_open_confirmed_orders()
    {
        var (_, svc) = Create();
        // Customer 2 has a 1,200 limit. 30 x 34.00 = 1,020 -> fits.
        var first = await svc.CreateAsync(new CreateOrderRequest(2, new() { new(2, 30) }));
        await svc.ConfirmAsync(first.Id);

        // 1,020 open + 10 x 34.00 = 1,360 -> over the limit
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            svc.CreateAsync(new CreateOrderRequest(2, new() { new(2, 10) })));
    }

    [Fact]
    public async Task Confirm_twice_is_rejected()
    {
        var (_, svc) = Create();
        var order = await svc.CreateAsync(new CreateOrderRequest(1, new() { new(1, 1) }));

        await svc.ConfirmAsync(order.Id);

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.ConfirmAsync(order.Id));
    }

    [Fact]
    public async Task Invoiced_order_cannot_be_cancelled()
    {
        var (db, svc) = Create();
        var order = await svc.CreateAsync(new CreateOrderRequest(1, new() { new(1, 1) }));
        var entity = await db.Orders.FirstAsync(o => o.Id == order.Id);
        entity.Status = OrderStatus.Invoiced;
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => svc.CancelAsync(order.Id));
    }

    [Fact]
    public async Task List_pages_and_filters_by_customer()
    {
        var (_, svc) = Create();
        for (var i = 0; i < 3; i++) await svc.CreateAsync(new CreateOrderRequest(1, new() { new(1, 1) }));
        await svc.CreateAsync(new CreateOrderRequest(2, new() { new(3, 1) }));

        var page = await svc.ListAsync(customerId: 1, page: 1, pageSize: 2);

        Assert.Equal(2, page.Count);
        Assert.All(page, o => Assert.Equal(1, o.CustomerId));
    }
}
