using System.ComponentModel.DataAnnotations;
using OrderApi.Models;

namespace OrderApi.Dtos;

public record LoginRequest(
    [Required] string Username,
    [Required] string Password);

public record LoginResponse(string AccessToken, DateTime ExpiresAtUtc);

public record OrderLineRequest(
    [Range(1, int.MaxValue)] int ProductId,
    [Range(1, 10_000)] int Quantity);

public record CreateOrderRequest(
    [Range(1, int.MaxValue)] int CustomerId,
    [MinLength(1)] List<OrderLineRequest> Lines);

public record OrderLineDto(int ProductId, string Sku, int Quantity, decimal UnitPrice, decimal LineTotal);

public record OrderDto(int Id, int CustomerId, OrderStatus Status, DateTime CreatedAtUtc, decimal Total, List<OrderLineDto> Lines);

/// <summary>Row returned by the Dapper sales report query.</summary>
public record DailySalesRow(DateTime Day, int Orders, decimal Revenue);
