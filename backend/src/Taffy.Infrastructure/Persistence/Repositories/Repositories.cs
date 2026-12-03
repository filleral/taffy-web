using Microsoft.EntityFrameworkCore;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Enums;

namespace Taffy.Infrastructure.Persistence.Repositories;

internal sealed class UserRepository(TaffyDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Users.Include(u => u.RefreshTokens.Where(t => t.RevokedAt == null))
            .FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

    public Task<User?> GetByRefreshTokenHashAsync(string tokenHash, CancellationToken ct) =>
        db.Users
            // Solo el token buscado y los activos (necesarios para revocar la familia).
            .Include(u => u.RefreshTokens.Where(t => t.TokenHash == tokenHash || t.RevokedAt == null))
            .AsSplitQuery()
            .FirstOrDefaultAsync(u => u.RefreshTokens.Any(t => t.TokenHash == tokenHash), ct);

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Email == normalizedEmail, ct);

    public async Task<PagedResult<User>> SearchAsync(string? term, bool onlyPendingLoyalty, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking();
        if (onlyPendingLoyalty)
        {
            query = query.Where(u => u.LoyaltyStatus == LoyaltyStatus.PendingVerification);
        }

        if (!string.IsNullOrWhiteSpace(term))
        {
            // ToLower funciona igual en SQL Server y PostgreSQL (en PostgreSQL Contains distingue mayúsculas).
            var t = term.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // ToLower() se traduce a SQL (LOWER); las sobrecargas con cultura no.
            query = query.Where(u => u.FullName.ToLower().Contains(t) || u.Email.Contains(t) || (u.Phone != null && u.Phone.Contains(t))
                || (u.InstagramHandle != null && u.InstagramHandle.Contains(t)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(u => u.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<User>(items, page, pageSize, total);
    }

    public void Add(User user) => db.Users.Add(user);
}

internal sealed class CategoryRepository(TaffyDbContext db) : ICategoryRepository
{
    public async Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken ct) =>
        await db.Categories.AsNoTracking().Where(c => !c.IsDeleted).OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);

    public Task<Category?> GetByIdAsync(Guid id, CancellationToken ct) => db.Categories.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted, ct);

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => db.Categories.AnyAsync(c => c.Id == id && !c.IsDeleted, ct);

    public Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct) =>
        db.Categories.AnyAsync(c => c.Slug == slug && (excludeId == null || c.Id != excludeId), ct);

    public Task<bool> HasProductsAsync(Guid id, CancellationToken ct) =>
        db.Products.AnyAsync(p => p.CategoryId == id && !p.IsDeleted, ct);

    public async Task<IReadOnlyDictionary<Guid, int>> CountProductsAsync(CancellationToken ct) =>
        await db.Products.Where(p => !p.IsDeleted).GroupBy(p => p.CategoryId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

    public void Add(Category category) => db.Categories.Add(category);
}

internal sealed class ProductRepository(TaffyDbContext db) : IProductRepository
{
    public Task<Product?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Products.Include(p => p.Category).Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Products.Include(p => p.Category).Where(p => ids.Contains(p.Id) && !p.IsDeleted).ToListAsync(ct);

    public async Task<IReadOnlyList<Product>> GetForUpdateAsync(Guid? categoryId, CancellationToken ct) =>
        await db.Products.Include(p => p.Category).Include(p => p.Images)
            .Where(p => !p.IsDeleted && (categoryId == null || p.CategoryId == categoryId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Product>> GetAllAsync(bool onlyAvailable, CancellationToken ct)
    {
        var query = db.Products.AsNoTracking().Include(p => p.Category).Include(p => p.Images).Where(p => !p.IsDeleted);
        if (onlyAvailable)
        {
            query = query.Where(p => p.IsAvailable);
        }

        return await query.ToListAsync(ct);
    }

    public Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct) =>
        db.Products.AnyAsync(p => p.Slug == slug && (excludeId == null || p.Id != excludeId), ct);

    public void Add(Product product) => db.Products.Add(product);
}

internal sealed class OrderRepository(TaffyDbContext db) : IOrderRepository
{
    private const string NextNumberSqlServer = "SELECT NEXT VALUE FOR [" + TaffyDbContext.OrderNumberSequence + "] AS [Value]";
    private const string NextNumberPostgres = "SELECT nextval('\"" + TaffyDbContext.OrderNumberSequence + "\"') AS \"Value\"";

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Orders.Include(o => o.Items).Include(o => o.User).FirstOrDefaultAsync(o => o.Id == id, ct);

    public Task<Order?> GetByTrackingCodeAsync(string trackingCode, CancellationToken ct) =>
        db.Orders.Include(o => o.Items).Include(o => o.User).FirstOrDefaultAsync(o => o.TrackingCode == trackingCode, ct);

    public async Task<IReadOnlyList<Order>> GetByUserAsync(Guid userId, CancellationToken ct) =>
        await db.Orders.AsNoTracking().Include(o => o.Items)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .Take(50)
            .ToListAsync(ct);

    public async Task<PagedResult<Order>> SearchAsync(OrderStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Orders.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(o => o.Status == status);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .Include(o => o.Items)
            .Include(o => o.User)
            .AsSplitQuery()
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<Order>(items, page, pageSize, total);
    }

    /// <summary>Secuencia de SQL Server: números consecutivos sin condiciones de carrera.</summary>
    public async Task<int> NextNumberAsync(CancellationToken ct)
    {
        // Secuencia de la base de datos: números consecutivos sin condiciones de carrera.
        if (db.Database.IsSqlServer())
        {
            return await db.Database.SqlQueryRaw<int>(NextNumberSqlServer).SingleAsync(ct);
        }

        if (db.Database.IsNpgsql())
        {
            return (int)await db.Database.SqlQueryRaw<long>(NextNumberPostgres).SingleAsync(ct);
        }

        return (await db.Orders.MaxAsync(o => (int?)o.Number, ct) ?? 1000) + 1;
    }

    public async Task<IReadOnlyList<DateTimeOffset>> GetQualifyingOrderDatesAsync(Guid userId, decimal minTotal, DateTimeOffset since, CancellationToken ct) =>
        await db.Orders.AsNoTracking()
            .Where(o => o.UserId == userId && o.Status == OrderStatus.Delivered && o.Total > minTotal && o.CreatedAt >= since)
            .Select(o => o.CreatedAt)
            .ToListAsync(ct);

    public void Add(Order order) => db.Orders.Add(order);
}
