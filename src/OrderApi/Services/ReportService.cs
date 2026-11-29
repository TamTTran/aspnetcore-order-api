using Dapper;
using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;

namespace OrderApi.Services;

public interface IReportService
{
    Task<IReadOnlyList<DailySalesRow>> DailySalesAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
}

/// <summary>
/// Read-side reporting. On SQL Server it uses a hand-written Dapper query (fast, no tracking);
/// on the in-memory provider (local demo / tests) it falls back to LINQ.
/// </summary>
public class ReportService : IReportService
{
    private readonly AppDbContext _db;

    public ReportService(AppDbContext db) => _db = db;

    private const string DailySalesSql = @"
SELECT  CAST(o.CreatedAtUtc AS date)          AS [Day],
        COUNT(DISTINCT o.Id)                  AS Orders,
        SUM(l.Quantity * l.UnitPrice)         AS Revenue
FROM    Orders o
JOIN    OrderLines l ON l.OrderId = o.Id
WHERE   o.Status IN (1, 2)                    -- Confirmed, Invoiced
  AND   o.CreatedAtUtc >= @FromUtc
  AND   o.CreatedAtUtc <  @ToUtc
GROUP BY CAST(o.CreatedAtUtc AS date)
ORDER BY [Day];";

    public async Task<IReadOnlyList<DailySalesRow>> DailySalesAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        if (_db.Database.IsSqlServer())
        {
            var conn = _db.Database.GetDbConnection();
            var rows = await conn.QueryAsync<DailySalesRow>(
                new CommandDefinition(DailySalesSql, new { FromUtc = fromUtc, ToUtc = toUtc }, cancellationToken: ct));
            return rows.ToList();
        }

        var data = await _db.Orders.AsNoTracking()
            .Where(o => (o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Invoiced)
                        && o.CreatedAtUtc >= fromUtc && o.CreatedAtUtc < toUtc)
            .Include(o => o.Lines)
            .ToListAsync(ct);

        return data.GroupBy(o => o.CreatedAtUtc.Date)
            .OrderBy(g => g.Key)
            .Select(g => new DailySalesRow(g.Key, g.Count(), g.Sum(o => o.Total)))
            .ToList();
    }
}
