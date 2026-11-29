using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderApi.Dtos;
using OrderApi.Services;

namespace OrderApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly ITokenService _tokens;
    public AuthController(ITokenService tokens) => _tokens = tokens;

    /// <summary>Get a JWT. Demo users: sales/sales123 (Sales), admin/admin123 (Admin).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public ActionResult<LoginResponse> Login(LoginRequest request) =>
        _tokens.Login(request) is { } res ? Ok(res) : Unauthorized();
}

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orders;
    public OrdersController(IOrderService orders) => _orders = orders;

    /// <summary>List orders, newest first. Optional filter by customer, paged.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> List(int? customerId, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        Ok(await _orders.ListAsync(customerId, page, pageSize, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDto>> Get(int id, CancellationToken ct) =>
        await _orders.GetAsync(id, ct) is { } o ? Ok(o) : NotFound();

    /// <summary>Create a draft order. Prices are read from the product catalogue; credit limit is enforced.</summary>
    [HttpPost]
    public async Task<ActionResult<OrderDto>> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var order = await _orders.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = order.Id }, order);
    }

    [HttpPost("{id:int}/confirm")]
    public async Task<ActionResult<OrderDto>> Confirm(int id, CancellationToken ct) => Ok(await _orders.ConfirmAsync(id, ct));

    /// <summary>Cancel an order. Admin only.</summary>
    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<OrderDto>> Cancel(int id, CancellationToken ct) => Ok(await _orders.CancelAsync(id, ct));
}

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Admin")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reports;
    public ReportsController(IReportService reports) => _reports = reports;

    /// <summary>Daily confirmed sales between two dates (UTC). Uses Dapper on SQL Server.</summary>
    [HttpGet("daily-sales")]
    public async Task<ActionResult<IReadOnlyList<DailySalesRow>>> DailySales(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var toUtc = (to ?? DateTime.UtcNow.Date.AddDays(1));
        var fromUtc = (from ?? toUtc.AddDays(-30));
        if (fromUtc >= toUtc) return BadRequest("'from' must be before 'to'.");
        return Ok(await _reports.DailySalesAsync(fromUtc, toUtc, ct));
    }
}
