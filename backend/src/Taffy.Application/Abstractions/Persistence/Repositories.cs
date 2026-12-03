using Taffy.Application.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Enums;

namespace Taffy.Application.Abstractions.Persistence;

// Interfaces segregadas por agregado (ISP). La implementación vive en Infrastructure (DIP).

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct);
    Task<User?> GetByRefreshTokenHashAsync(string tokenHash, CancellationToken ct);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct);
    Task<PagedResult<User>> SearchAsync(string? term, bool onlyPendingLoyalty, int page, int pageSize, CancellationToken ct);
    void Add(User user);
}

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> GetAllAsync(CancellationToken ct);
    Task<Category?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<bool> ExistsAsync(Guid id, CancellationToken ct);
    Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct);
    Task<bool> HasProductsAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, int>> CountProductsAsync(CancellationToken ct);
    void Add(Category category);
    void Remove(Category category);
}

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<IReadOnlyList<Product>> GetAllAsync(bool onlyAvailable, CancellationToken ct);

    /// <summary>Platos activos (no eliminados) de una categoría, o de todo el menú si es null. Con seguimiento para editar.</summary>
    Task<IReadOnlyList<Product>> GetForUpdateAsync(Guid? categoryId, CancellationToken ct);
    Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct);
    void Add(Product product);
}

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<Order?> GetByTrackingCodeAsync(string trackingCode, CancellationToken ct);
    Task<IReadOnlyList<Order>> GetByUserAsync(Guid userId, CancellationToken ct);
    Task<PagedResult<Order>> SearchAsync(OrderStatus? status, int page, int pageSize, CancellationToken ct);
    Task<int> NextNumberAsync(CancellationToken ct);
    /// <summary>Fechas (UTC) de los pedidos entregados que califican para sello.</summary>
    Task<IReadOnlyList<DateTimeOffset>> GetQualifyingOrderDatesAsync(Guid userId, decimal minTotal, DateTimeOffset since, CancellationToken ct);
    void Add(Order order);
}

/// <summary>Consultas de solo lectura optimizadas para el panel de administración.</summary>
public interface IDashboardReadService
{
    Task<Features.Dashboard.DashboardDto> GetAsync(DateTimeOffset now, CancellationToken ct);
}
