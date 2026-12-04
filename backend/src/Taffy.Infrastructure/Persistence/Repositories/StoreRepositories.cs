using Microsoft.EntityFrameworkCore;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Domain.Entities;

namespace Taffy.Infrastructure.Persistence.Repositories;

internal sealed class ProductImageRepository(TaffyDbContext db) : IProductImageRepository
{
    public async Task<IReadOnlyList<ProductImage>> GetForProductAsync(Guid productId, CancellationToken ct) =>
        await db.ProductImages.Where(i => i.ProductId == productId).OrderBy(i => i.SortOrder).ToListAsync(ct);

    public Task<ProductImage?> GetAsync(Guid id, CancellationToken ct) => db.ProductImages.FirstOrDefaultAsync(i => i.Id == id, ct);

    public async Task<(byte[] Data, string ContentType)?> GetContentAsync(Guid id, CancellationToken ct)
    {
        var row = await db.ProductImageData.AsNoTracking()
            .Where(d => d.ImageId == id)
            .Join(db.ProductImages, d => d.ImageId, i => i.Id, (d, i) => new { d.Data, i.ContentType })
            .FirstOrDefaultAsync(ct);
        return row is null ? null : (row.Data, row.ContentType);
    }

    public void Add(ProductImage image, ProductImageData data)
    {
        db.ProductImages.Add(image);
        db.ProductImageData.Add(data);
    }

    public void Remove(ProductImage image) => db.ProductImages.Remove(image); // los bytes se borran en cascada
}

internal sealed class SupplyRepository(TaffyDbContext db) : ISupplyRepository
{
    public async Task<IReadOnlyList<Supply>> GetAllAsync(CancellationToken ct) =>
        await db.Supplies.Where(s => !s.IsDeleted).ToListAsync(ct);

    public Task<Supply?> GetAsync(Guid id, CancellationToken ct) => db.Supplies.FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);

    public async Task<IReadOnlyList<Supply>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        ids.Count == 0 ? [] : await db.Supplies.Where(s => ids.Contains(s.Id)).ToListAsync(ct);

    public async Task<bool> NameExistsAsync(string name, Guid? excludeId, CancellationToken ct)
    {
        // Pocos insumos: se compara en memoria, sin depender de la intercalación del motor.
        var names = await db.Supplies.Where(s => !s.IsDeleted && (excludeId == null || s.Id != excludeId)).Select(s => s.Name).ToListAsync(ct);
        return names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
    }

    public void Add(Supply supply) => db.Supplies.Add(supply);

    public async Task<IReadOnlyList<RecipeItem>> GetRecipesAsync(IReadOnlyCollection<Guid>? productIds, CancellationToken ct)
    {
        if (productIds is { Count: 0 })
        {
            return [];
        }

        var query = db.RecipeItems.AsQueryable();
        if (productIds is not null)
        {
            query = query.Where(r => productIds.Contains(r.ProductId));
        }

        return await query.ToListAsync(ct);
    }

    public async Task ReplaceRecipeAsync(Guid productId, IReadOnlyList<RecipeItem> items, CancellationToken ct)
    {
        var current = await db.RecipeItems.Where(r => r.ProductId == productId).ToListAsync(ct);
        db.RecipeItems.RemoveRange(current);
        db.RecipeItems.AddRange(items);
    }

    public Task<bool> IsUsedInRecipesAsync(Guid supplyId, CancellationToken ct) => db.RecipeItems.AnyAsync(r => r.SupplyId == supplyId, ct);

    public void AddMovement(StockMovement movement) => db.StockMovements.Add(movement);

    public async Task<IReadOnlyList<StockMovement>> GetMovementsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) =>
        await db.StockMovements.AsNoTracking().Include(m => m.Supply).Where(m => m.At >= from && m.At < to).ToListAsync(ct);
}

internal sealed class StoreRepository(TaffyDbContext db) : IStoreRepository
{
    public void AddSale(Sale sale) => db.Sales.Add(sale);

    public Task<Sale?> GetSaleAsync(Guid id, CancellationToken ct) => db.Sales.Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<bool> SaleExistsForOrderAsync(Guid orderId, CancellationToken ct) => db.Sales.AnyAsync(s => s.OrderId == orderId, ct);

    public async Task<IReadOnlyList<Sale>> GetSalesAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) =>
        await db.Sales.AsNoTracking().Include(s => s.Lines).Where(s => s.At >= from && s.At < to).ToListAsync(ct);

    public Task<bool> AnySalesAsync(CancellationToken ct) => db.Sales.AnyAsync(s => s.Channel == SaleChannel.Local, ct);

    public void AddExpense(Expense expense) => db.Expenses.Add(expense);

    public Task<Expense?> GetExpenseAsync(Guid id, CancellationToken ct) => db.Expenses.Include(e => e.Lines).FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<Expense>> GetExpensesAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) =>
        await db.Expenses.AsNoTracking().Include(e => e.Lines).Where(e => e.At >= from && e.At < to).ToListAsync(ct);

    public void RemoveExpense(Expense expense) => db.Expenses.Remove(expense);

    public async Task<StoreTotals> GetTotalsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var sales = db.Sales.Where(s => !s.IsVoided && s.At >= from && s.At < to);
        var expenses = db.Expenses.Where(e => e.At >= from && e.At < to);
        var own = db.OwnMovements.Where(m => m.At >= from && m.At < to);
        return new StoreTotals(
            await sales.SumAsync(s => s.Total, ct),
            await sales.SumAsync(s => s.Cost, ct),
            await expenses.Where(e => e.Kind != ExpenseKind.InversionInicial).SumAsync(e => e.Total, ct),
            await expenses.Where(e => e.Kind == ExpenseKind.InversionInicial).SumAsync(e => e.Total, ct),
            await own.Where(m => m.Kind == OwnMovementKind.Salario).SumAsync(m => m.Amount, ct),
            await own.Where(m => m.Kind == OwnMovementKind.PagoInversion).SumAsync(m => m.Amount, ct));
    }

    public void AddCredit(CreditEntry entry) => db.CreditEntries.Add(entry);

    public Task<CreditEntry?> GetCreditAsync(Guid id, CancellationToken ct) => db.CreditEntries.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CreditEntry>> GetCreditsAsync(CancellationToken ct) => await db.CreditEntries.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<CreditEntry>> GetCreditsBySaleAsync(Guid saleId, CancellationToken ct) =>
        await db.CreditEntries.Where(c => c.SaleId == saleId).ToListAsync(ct);

    public void RemoveCredit(CreditEntry entry) => db.CreditEntries.Remove(entry);

    public Task<CashClosing?> GetClosingAsync(DateOnly date, CancellationToken ct) => db.CashClosings.FirstOrDefaultAsync(c => c.Date == date, ct);

    public async Task<IReadOnlyList<CashClosing>> GetClosingsAsync(DateOnly from, DateOnly to, CancellationToken ct) =>
        await db.CashClosings.AsNoTracking().Where(c => c.Date >= from && c.Date <= to).ToListAsync(ct);

    public void AddClosing(CashClosing closing) => db.CashClosings.Add(closing);

    public void AddOwnMovement(OwnMovement movement) => db.OwnMovements.Add(movement);

    public Task<OwnMovement?> GetOwnMovementAsync(Guid id, CancellationToken ct) => db.OwnMovements.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<OwnMovement>> GetOwnMovementsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) =>
        await db.OwnMovements.AsNoTracking().Where(m => m.At >= from && m.At < to).ToListAsync(ct);

    public void RemoveOwnMovement(OwnMovement movement) => db.OwnMovements.Remove(movement);

    public async Task<StoreSettings> GetSettingsAsync(CancellationToken ct)
    {
        var settings = await db.StoreSettings.FirstOrDefaultAsync(s => s.Id == StoreSettings.SingletonId, ct);
        if (settings is null)
        {
            settings = StoreSettings.CreateDefault();
            db.StoreSettings.Add(settings);
        }

        return settings;
    }

    public async Task<IReadOnlyList<FixedCost>> GetFixedCostsAsync(CancellationToken ct) => await db.FixedCosts.ToListAsync(ct);

    public Task<FixedCost?> GetFixedCostAsync(Guid id, CancellationToken ct) => db.FixedCosts.FirstOrDefaultAsync(c => c.Id == id, ct);

    public void AddFixedCost(FixedCost cost) => db.FixedCosts.Add(cost);

    public void RemoveFixedCost(FixedCost cost) => db.FixedCosts.Remove(cost);

    public async Task<IReadOnlyList<ShoppingItem>> GetShoppingAsync(CancellationToken ct) => await db.ShoppingItems.ToListAsync(ct);

    public Task<ShoppingItem?> GetShoppingItemAsync(Guid id, CancellationToken ct) => db.ShoppingItems.FirstOrDefaultAsync(i => i.Id == id, ct);

    public void AddShopping(ShoppingItem item) => db.ShoppingItems.Add(item);

    public void RemoveShopping(ShoppingItem item) => db.ShoppingItems.Remove(item);
}

internal sealed class ConsentRepository(TaffyDbContext db) : IConsentRepository
{
    public void Add(PolicyConsent consent) => db.PolicyConsents.Add(consent);
}
