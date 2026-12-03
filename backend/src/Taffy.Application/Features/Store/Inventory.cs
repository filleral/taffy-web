using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Store;

// Hojas "Insumos", "Recetas" y "Productos" del Excel.

public sealed record SupplyDto(
    Guid Id,
    string Name,
    string Unit,
    decimal PackPrice,
    decimal PackSize,
    decimal UnitCost,
    decimal Stock,
    decimal MinStock,
    DateTimeOffset? LastCountAt,
    string State,
    decimal DailyUse,
    decimal? DaysLeft,
    int UsedInProducts);

public sealed record UpsertSupplyRequest(string Name, string Unit, decimal PackPrice, decimal PackSize, decimal MinStock, decimal? Stock = null);

internal static class SupplyRules
{
    public static IEnumerable<Error> Validate(UpsertSupplyRequest r)
    {
        foreach (var e in StoreRules.Text(r.Name, "name", 120, required: true)) { yield return e; }
        foreach (var e in StoreRules.Text(r.Unit, "unit", 20, required: true)) { yield return e; }
        foreach (var e in StoreRules.Money(r.PackPrice, "packPrice", allowZero: true)) { yield return e; }
        foreach (var e in StoreRules.Quantity(r.PackSize, "packSize")) { yield return e; }
        if (r.MinStock is < 0 or > 1_000_000)
        {
            yield return Error.Validation("minStock", "El stock mínimo no es válido.");
        }

        if (r.Stock is < -1_000_000 or > 1_000_000)
        {
            yield return Error.Validation("stock", "El stock no es válido.");
        }
    }
}

/// <summary>Consumo de insumos según las recetas de lo vendido.</summary>
internal static class Consumption
{
    public static Dictionary<Guid, decimal> For(IEnumerable<(Guid? ProductId, int Quantity)> lines, IEnumerable<RecipeItem> recipes)
    {
        var byProduct = recipes.GroupBy(r => r.ProductId).ToDictionary(g => g.Key, g => g.ToList());
        var result = new Dictionary<Guid, decimal>();
        foreach (var (productId, qty) in lines)
        {
            if (productId is not { } id || !byProduct.TryGetValue(id, out var items))
            {
                continue;
            }

            foreach (var item in items)
            {
                result[item.SupplyId] = result.GetValueOrDefault(item.SupplyId) + (item.Quantity * qty);
            }
        }

        return result;
    }
}

public sealed record GetSuppliesQuery : IQuery<IReadOnlyList<SupplyDto>>;

internal sealed class GetSuppliesHandler(ISupplyRepository supplies, IStoreRepository store, IClock clock)
    : IRequestHandler<GetSuppliesQuery, IReadOnlyList<SupplyDto>>
{
    private const int UsageWindowDays = 14;

    public async Task<Result<IReadOnlyList<SupplyDto>>> Handle(GetSuppliesQuery request, CancellationToken cancellationToken)
    {
        var all = await supplies.GetAllAsync(cancellationToken);
        var recipes = await supplies.GetRecipesAsync(null, cancellationToken);
        var now = clock.UtcNow;
        var sales = await store.GetSalesAsync(now.AddDays(-UsageWindowDays), now, cancellationToken);
        var lines = sales.Where(s => !s.IsVoided).SelectMany(s => s.Lines).Select(l => (l.ProductId, l.Quantity));
        var used = Consumption.For(lines, recipes);
        var salesDays = Math.Max(1, sales.Where(s => !s.IsVoided).Select(s => s.At.UtcDateTime.Date).Distinct().Count());
        var usage = recipes.GroupBy(r => r.SupplyId).ToDictionary(g => g.Key, g => g.Select(r => r.ProductId).Distinct().Count());

        return all.OrderBy(s => StoreMath.SupplyState(s) == "Comprar ya" ? 0 : 1).ThenBy(s => s.Name)
            .Select(s =>
            {
                var daily = Math.Round(used.GetValueOrDefault(s.Id) / salesDays, 2);
                decimal? daysLeft = daily > 0 ? Math.Round(Math.Max(0, s.Stock) / daily, 1) : null;
                return new SupplyDto(s.Id, s.Name, s.Unit, s.PackPrice, s.PackSize, Math.Round(s.UnitCost, 2), s.Stock, s.MinStock,
                    s.LastCountAt, StoreMath.SupplyState(s), daily, daysLeft, usage.GetValueOrDefault(s.Id));
            })
            .ToList();
    }
}

public sealed record CreateSupplyCommand(UpsertSupplyRequest Data) : ICommand<Guid>;

internal sealed class CreateSupplyValidator : IValidator<CreateSupplyCommand>
{
    public IEnumerable<Error> Validate(CreateSupplyCommand r) => SupplyRules.Validate(r.Data);
}

internal sealed class CreateSupplyHandler(ISupplyRepository supplies, IClock clock, IUnitOfWork uow) : IRequestHandler<CreateSupplyCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateSupplyCommand request, CancellationToken cancellationToken)
    {
        var d = request.Data;
        if (await supplies.NameExistsAsync(d.Name.Trim(), null, cancellationToken))
        {
            return StoreErrors.SupplyNameInUse;
        }

        var supply = new Supply(d.Name, d.Unit, d.PackPrice, d.PackSize, d.MinStock);
        if (d.Stock is { } stock)
        {
            supply.SetCount(stock, clock.UtcNow);
        }

        supplies.Add(supply);
        await uow.SaveChangesAsync(cancellationToken);
        return supply.Id;
    }
}

public sealed record UpdateSupplyCommand(Guid Id, UpsertSupplyRequest Data) : ICommand<Unit>;

internal sealed class UpdateSupplyValidator : IValidator<UpdateSupplyCommand>
{
    public IEnumerable<Error> Validate(UpdateSupplyCommand r) => SupplyRules.Validate(r.Data);
}

internal sealed class UpdateSupplyHandler(ISupplyRepository supplies, IUnitOfWork uow) : IRequestHandler<UpdateSupplyCommand, Unit>
{
    public async Task<Result<Unit>> Handle(UpdateSupplyCommand request, CancellationToken cancellationToken)
    {
        var supply = await supplies.GetAsync(request.Id, cancellationToken);
        if (supply is null)
        {
            return StoreErrors.SupplyNotFound;
        }

        var d = request.Data;
        if (await supplies.NameExistsAsync(d.Name.Trim(), supply.Id, cancellationToken))
        {
            return StoreErrors.SupplyNameInUse;
        }

        supply.Update(d.Name, d.Unit, d.PackPrice, d.PackSize, d.MinStock);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record DeleteSupplyCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteSupplyHandler(ISupplyRepository supplies, IUnitOfWork uow) : IRequestHandler<DeleteSupplyCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteSupplyCommand request, CancellationToken cancellationToken)
    {
        var supply = await supplies.GetAsync(request.Id, cancellationToken);
        if (supply is null)
        {
            return StoreErrors.SupplyNotFound;
        }

        if (await supplies.IsUsedInRecipesAsync(supply.Id, cancellationToken))
        {
            return StoreErrors.SupplyInRecipes;
        }

        supply.Delete();
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Conteo físico (lo que hay de verdad) o merma (lo que se dañó/botó).</summary>
public sealed record AdjustSupplyCommand(Guid Id, StockMovementKind Kind, decimal Quantity, string? Note) : ICommand<Unit>;

internal sealed class AdjustSupplyValidator : IValidator<AdjustSupplyCommand>
{
    public IEnumerable<Error> Validate(AdjustSupplyCommand r)
    {
        if (r.Quantity is < 0 or > 1_000_000 || (r.Kind == StockMovementKind.Merma && r.Quantity == 0))
        {
            yield return Error.Validation("quantity", "La cantidad no es válida.");
        }

        foreach (var e in StoreRules.Text(r.Note, "note", 200)) { yield return e; }
    }
}

internal sealed class AdjustSupplyHandler(ISupplyRepository supplies, IClock clock, IUnitOfWork uow) : IRequestHandler<AdjustSupplyCommand, Unit>
{
    public async Task<Result<Unit>> Handle(AdjustSupplyCommand request, CancellationToken cancellationToken)
    {
        var supply = await supplies.GetAsync(request.Id, cancellationToken);
        if (supply is null)
        {
            return StoreErrors.SupplyNotFound;
        }

        var now = clock.UtcNow;
        if (request.Kind == StockMovementKind.Conteo)
        {
            var diff = request.Quantity - supply.Stock;
            supply.SetCount(request.Quantity, now);
            supplies.AddMovement(new StockMovement(supply.Id, StockMovementKind.Conteo, diff, now, request.Note));
        }
        else
        {
            supply.Consume(request.Quantity);
            supplies.AddMovement(new StockMovement(supply.Id, StockMovementKind.Merma, request.Quantity, now, request.Note));
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record StockMovementDto(Guid Id, Guid SupplyId, string Supply, string Unit, string Kind, decimal Quantity, decimal Value, DateTimeOffset At, string? Note);

public sealed record GetStockMovementsQuery(int Days = 30) : IQuery<IReadOnlyList<StockMovementDto>>;

internal sealed class GetStockMovementsHandler(ISupplyRepository supplies, IClock clock)
    : IRequestHandler<GetStockMovementsQuery, IReadOnlyList<StockMovementDto>>
{
    public async Task<Result<IReadOnlyList<StockMovementDto>>> Handle(GetStockMovementsQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var list = await supplies.GetMovementsAsync(now.AddDays(-Math.Clamp(request.Days, 1, 366)), now, cancellationToken);
        return list.OrderByDescending(m => m.At)
            .Select(m => new StockMovementDto(m.Id, m.SupplyId, m.Supply?.Name ?? "", m.Supply?.Unit ?? "", m.Kind.ToString(), m.Quantity,
                Math.Round(m.Quantity * (m.Supply?.UnitCost ?? 0), 0), m.At, m.Note))
            .ToList();
    }
}

// ---------- Recetas y costos (hoja Productos) ----------

public sealed record RecipeLineDto(Guid SupplyId, string Supply, string Unit, decimal Quantity, decimal Cost);

public sealed record ProductCostDto(
    Guid ProductId,
    string Name,
    string Category,
    bool IsFood,
    decimal Price,
    decimal Cost,
    decimal Margin,
    decimal TargetMargin,
    decimal RecommendedPrice,
    string Action,
    IReadOnlyList<RecipeLineDto> Recipe);

public sealed record GetProductCostsQuery : IQuery<IReadOnlyList<ProductCostDto>>;

internal sealed class GetProductCostsHandler(IProductRepository products, ISupplyRepository supplies, IStoreRepository store)
    : IRequestHandler<GetProductCostsQuery, IReadOnlyList<ProductCostDto>>
{
    public async Task<Result<IReadOnlyList<ProductCostDto>>> Handle(GetProductCostsQuery request, CancellationToken cancellationToken)
    {
        var items = await products.GetAllAsync(onlyAvailable: false, cancellationToken);
        var settings = await store.GetSettingsAsync(cancellationToken);
        var allSupplies = (await supplies.GetAllAsync(cancellationToken)).ToDictionary(s => s.Id);
        var recipes = (await supplies.GetRecipesAsync(null, cancellationToken)).GroupBy(r => r.ProductId).ToDictionary(g => g.Key, g => g.ToList());

        return items.OrderBy(p => p.Category?.SortOrder).ThenBy(p => p.SortOrder).ThenBy(p => p.Name)
            .Select(p => ProductCosting.Build(p, recipes.GetValueOrDefault(p.Id) ?? [], allSupplies, settings))
            .ToList();
    }
}

internal static class ProductCosting
{
    public static ProductCostDto Build(Product p, IReadOnlyList<RecipeItem> recipe, IReadOnlyDictionary<Guid, Supply> supplies, StoreSettings settings)
    {
        var cost = StoreMath.RecipeCost(recipe, supplies);
        var target = StoreMath.TargetMargin(p.Category?.Icon, settings);
        var margin = StoreMath.Margin(p.Price, cost);
        var recommended = StoreMath.RecommendedPrice(cost, target);
        var action = recipe.Count == 0 ? "Sin receta" : margin + 0.05m < target ? "Subir precio" : "OK";
        var lines = recipe
            .Select(r => supplies.TryGetValue(r.SupplyId, out var s)
                ? new RecipeLineDto(s.Id, s.Name, s.Unit, r.Quantity, Math.Round(r.Quantity * s.UnitCost, 0))
                : new RecipeLineDto(r.SupplyId, "(insumo eliminado)", "", r.Quantity, 0))
            .OrderByDescending(l => l.Cost)
            .ToList();
        return new ProductCostDto(p.Id, p.Name, p.Category?.Name ?? "", StoreMath.IsFood(p.Category?.Icon), p.Price, cost, margin, target,
            recommended, action, lines);
    }
}

public sealed record RecipeLineRequest(Guid SupplyId, decimal Quantity);

public sealed record SetRecipeCommand(Guid ProductId, IReadOnlyList<RecipeLineRequest> Items) : ICommand<Unit>;

internal sealed class SetRecipeValidator : IValidator<SetRecipeCommand>
{
    public IEnumerable<Error> Validate(SetRecipeCommand r)
    {
        if (r.Items.Count > 40)
        {
            yield return Error.Validation("items", "Máximo 40 ingredientes.");
        }

        if (r.Items.Select(i => i.SupplyId).Distinct().Count() != r.Items.Count)
        {
            yield return Error.Validation("items", "Hay ingredientes repetidos.");
        }

        foreach (var i in r.Items)
        {
            foreach (var e in StoreRules.Quantity(i.Quantity, "quantity")) { yield return e; }
        }
    }
}

internal sealed class SetRecipeHandler(IProductRepository products, ISupplyRepository supplies, IUnitOfWork uow) : IRequestHandler<SetRecipeCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SetRecipeCommand request, CancellationToken cancellationToken)
    {
        if (await products.GetByIdAsync(request.ProductId, cancellationToken) is null)
        {
            return DomainErrors.Product.NotFound;
        }

        var ids = request.Items.Select(i => i.SupplyId).ToList();
        var found = await supplies.GetByIdsAsync(ids, cancellationToken);
        if (found.Count != ids.Count)
        {
            return StoreErrors.SupplyNotFound;
        }

        await supplies.ReplaceRecipeAsync(request.ProductId,
            request.Items.Select(i => new RecipeItem(request.ProductId, i.SupplyId, i.Quantity)).ToList(), cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Aplica el precio recomendado (según la receta y el margen objetivo).</summary>
public sealed record ApplyRecommendedPriceCommand(Guid ProductId) : ICommand<decimal>;

internal sealed class ApplyRecommendedPriceHandler(IProductRepository products, ISupplyRepository supplies, IStoreRepository store, IUnitOfWork uow)
    : IRequestHandler<ApplyRecommendedPriceCommand, decimal>
{
    public async Task<Result<decimal>> Handle(ApplyRecommendedPriceCommand request, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(request.ProductId, cancellationToken);
        if (product is null)
        {
            return DomainErrors.Product.NotFound;
        }

        var recipe = await supplies.GetRecipesAsync([product.Id], cancellationToken);
        var all = (await supplies.GetByIdsAsync(recipe.Select(r => r.SupplyId).ToList(), cancellationToken)).ToDictionary(s => s.Id);
        var dto = ProductCosting.Build(product, recipe, all, await store.GetSettingsAsync(cancellationToken));
        if (dto.RecommendedPrice <= 0)
        {
            return Error.Validation("recipe", "El plato no tiene receta: no se puede calcular el precio.");
        }

        var result = product.ChangePrice(dto.RecommendedPrice);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return dto.RecommendedPrice;
    }
}

/// <summary>Merma de un plato ya preparado (se cayó, se quemó): descuenta los insumos de su receta.</summary>
public sealed record WasteProductCommand(Guid ProductId, int Quantity, string? Note) : ICommand<decimal>;

internal sealed class WasteProductValidator : IValidator<WasteProductCommand>
{
    public IEnumerable<Error> Validate(WasteProductCommand r)
    {
        if (r.Quantity is < 1 or > 500)
        {
            yield return Error.Validation("quantity", "La cantidad debe estar entre 1 y 500.");
        }

        foreach (var e in StoreRules.Text(r.Note, "note", 150)) { yield return e; }
    }
}

internal sealed class WasteProductHandler(IProductRepository products, ISupplyRepository supplies, IClock clock, IUnitOfWork uow)
    : IRequestHandler<WasteProductCommand, decimal>
{
    public async Task<Result<decimal>> Handle(WasteProductCommand request, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(request.ProductId, cancellationToken);
        if (product is null)
        {
            return DomainErrors.Product.NotFound;
        }

        var recipe = await supplies.GetRecipesAsync([product.Id], cancellationToken);
        if (recipe.Count == 0)
        {
            return Error.Validation("recipe", "Ese plato no tiene receta: registra la merma por insumo en Insumos.");
        }

        var byId = (await supplies.GetByIdsAsync(recipe.Select(r => r.SupplyId).ToList(), cancellationToken)).ToDictionary(s => s.Id);
        var now = clock.UtcNow;
        var note = $"{request.Quantity} × {product.Name}" + (string.IsNullOrWhiteSpace(request.Note) ? "" : $": {request.Note.Trim()}");
        decimal value = 0;
        foreach (var item in recipe)
        {
            if (!byId.TryGetValue(item.SupplyId, out var supply))
            {
                continue;
            }

            var qty = item.Quantity * request.Quantity;
            supply.Consume(qty);
            supplies.AddMovement(new StockMovement(supply.Id, StockMovementKind.Merma, qty, now, note));
            value += qty * supply.UnitCost;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Math.Round(value, 0);
    }
}
