using Taffy.Domain.Entities;

namespace Taffy.Application.Abstractions.Persistence;

/// <summary>Fotos de los platos.</summary>
public interface IProductImageRepository
{
    Task<IReadOnlyList<ProductImage>> GetForProductAsync(Guid productId, CancellationToken ct);
    Task<ProductImage?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Bytes y tipo de una foto (para servirla). Null si no existe.</summary>
    Task<(byte[] Data, string ContentType)?> GetContentAsync(Guid id, CancellationToken ct);
    void Add(ProductImage image, ProductImageData data);
    void Remove(ProductImage image);
}

/// <summary>Inventario de insumos y recetas.</summary>
public interface ISupplyRepository
{
    Task<IReadOnlyList<Supply>> GetAllAsync(CancellationToken ct);
    Task<Supply?> GetAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Supply>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct);
    void Add(Supply supply);

    Task<IReadOnlyList<RecipeItem>> GetRecipesAsync(IReadOnlyCollection<Guid>? productIds, CancellationToken ct);
    Task ReplaceRecipeAsync(Guid productId, IReadOnlyList<RecipeItem> items, CancellationToken ct);
    Task<bool> IsUsedInRecipesAsync(Guid supplyId, CancellationToken ct);

    void AddMovement(StockMovement movement);
    Task<IReadOnlyList<StockMovement>> GetMovementsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
}

/// <summary>Ventas, compras/gastos, fiados, cierres, cuentas y metas.</summary>
public interface IStoreRepository
{
    // Ventas
    void AddSale(Sale sale);
    Task<Sale?> GetSaleAsync(Guid id, CancellationToken ct);
    Task<bool> SaleExistsForOrderAsync(Guid orderId, CancellationToken ct);
    Task<IReadOnlyList<Sale>> GetSalesAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
    Task<bool> AnySalesAsync(CancellationToken ct);

    // Compras y gastos
    void AddExpense(Expense expense);
    Task<Expense?> GetExpenseAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<Expense>> GetExpensesAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
    void RemoveExpense(Expense expense);

    /// <summary>Totales históricos (sin anuladas) para la recuperación de la inversión.</summary>
    Task<StoreTotals> GetTotalsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct);

    // Fiados
    void AddCredit(CreditEntry entry);
    Task<CreditEntry?> GetCreditAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CreditEntry>> GetCreditsAsync(CancellationToken ct);
    Task<IReadOnlyList<CreditEntry>> GetCreditsBySaleAsync(Guid saleId, CancellationToken ct);
    void RemoveCredit(CreditEntry entry);

    // Cierres
    Task<CashClosing?> GetClosingAsync(DateOnly date, CancellationToken ct);
    Task<IReadOnlyList<CashClosing>> GetClosingsAsync(DateOnly from, DateOnly to, CancellationToken ct);
    void AddClosing(CashClosing closing);

    // Movimientos propios
    void AddOwnMovement(OwnMovement movement);
    Task<OwnMovement?> GetOwnMovementAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<OwnMovement>> GetOwnMovementsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
    void RemoveOwnMovement(OwnMovement movement);

    // Metas y gastos fijos
    Task<StoreSettings> GetSettingsAsync(CancellationToken ct);
    Task<IReadOnlyList<FixedCost>> GetFixedCostsAsync(CancellationToken ct);
    Task<FixedCost?> GetFixedCostAsync(Guid id, CancellationToken ct);
    void AddFixedCost(FixedCost cost);
    void RemoveFixedCost(FixedCost cost);

    // Por comprar
    Task<IReadOnlyList<ShoppingItem>> GetShoppingAsync(CancellationToken ct);
    Task<ShoppingItem?> GetShoppingItemAsync(Guid id, CancellationToken ct);
    void AddShopping(ShoppingItem item);
    void RemoveShopping(ShoppingItem item);
}

public sealed record StoreTotals(decimal Sales, decimal Cost, decimal Expenses, decimal Investment, decimal SalaryPaid, decimal InvestmentPaid);

/// <summary>Registro de autorizaciones de tratamiento de datos.</summary>
public interface IConsentRepository
{
    void Add(PolicyConsent consent);
}
