using Microsoft.EntityFrameworkCore;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Features.Dashboard;
using Taffy.Domain.Enums;
using Taffy.Infrastructure.Services;

namespace Taffy.Infrastructure.Persistence;

internal sealed class DashboardReadService(TaffyDbContext db, BusinessSettings settings) : IDashboardReadService
{
    public async Task<DashboardDto> GetAsync(DateTimeOffset now, CancellationToken ct)
    {
        var zone = settings.TimeZone;
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var from = ToUtcStartOfDay(localToday.AddDays(-6), zone);
        var from30 = ToUtcStartOfDay(localToday.AddDays(-29), zone);

        // Proyección mínima: solo las columnas necesarias.
        var recent = await db.Orders.AsNoTracking()
            .Where(o => o.CreatedAt >= from && o.Status != OrderStatus.Cancelled)
            .Select(o => new { o.CreatedAt, o.Total })
            .ToListAsync(ct);

        var byDay = recent
            .GroupBy(o => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(o.CreatedAt, zone).DateTime))
            .ToDictionary(g => g.Key, g => (Total: g.Sum(x => x.Total), Count: g.Count()));

        var last7 = Enumerable.Range(0, 7)
            .Select(i => localToday.AddDays(i - 6))
            .Select(d => byDay.TryGetValue(d, out var v) ? new DailySalesDto(d, v.Total, v.Count) : new DailySalesDto(d, 0, 0))
            .ToList();

        var today = last7[^1];

        var topProducts = await db.OrderItems.AsNoTracking()
            .Where(i => db.Orders.Any(o => o.Id == i.OrderId && o.CreatedAt >= from30 && o.Status != OrderStatus.Cancelled))
            .GroupBy(i => i.ProductName)
            .Select(g => new { Name = g.Key, Units = g.Sum(i => i.Quantity), Revenue = g.Sum(i => i.UnitPrice * i.Quantity) })
            .OrderByDescending(t => t.Units)
            .Take(5)
            .ToListAsync(ct);

        var pending = await db.Orders.CountAsync(o => o.Status == OrderStatus.Pending || o.Status == OrderStatus.Preparing, ct);
        var customers = await db.Orders.Where(o => o.CreatedAt >= from30 && o.UserId != null).Select(o => o.UserId).Distinct().CountAsync(ct);

        return new DashboardDto(
            today.Total,
            today.Orders,
            today.Orders == 0 ? 0 : Math.Round(today.Total / today.Orders, 0),
            pending,
            customers,
            last7,
            topProducts.Select(t => new TopProductDto(t.Name, t.Units, t.Revenue)).ToList());
    }

    private static DateTimeOffset ToUtcStartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
    }
}
