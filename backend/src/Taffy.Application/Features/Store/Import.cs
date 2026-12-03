using System.Globalization;
using System.Text;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;

namespace Taffy.Application.Features.Store;

// Importación única del Excel "Caja TAFFY". El navegador del admin lee el .xlsx y envía estas filas:
// los datos van directo del computador del dueño a su base de datos (nunca pasan por GitHub).

public sealed record ImportSupply(string Name, string Unit, decimal PackPrice, decimal PackSize, decimal? Stock, decimal? MinStock);

public sealed record ImportRecipe(string Product, string Supply, decimal Quantity);

public sealed record ImportRegistroRow(int Row, DateOnly Date, string Type, string? Category, string Product, decimal Quantity, decimal Amount,
    string? Method, string? Note, decimal? Cost);

public sealed record ImportPurchase(DateOnly Date, string? Supplier, string? Invoice, string Product, decimal Quantity, decimal UnitPrice, decimal Total,
    string? Type, string? PaidWith);

public sealed record ImportClosing(DateOnly Date, decimal Base, decimal? Counted, string? Note);

public sealed record ImportMovement(DateOnly Date, string? From, string? To, decimal Amount, string? Note);

public sealed record ImportFixedCost(string Concept, decimal Amount, int EveryDays);

public sealed record ImportShopping(string Name, string? Purpose, string? Quantity, decimal Estimated, decimal? Real, bool Bought, string? Note);

public sealed record ImportBalances(DateOnly Date, int? AfterRow, decimal Cash, decimal Nu, decimal? NuYieldPercent);

public sealed record StoreImportRequest(
    bool Force,
    IReadOnlyList<ImportSupply> Supplies,
    IReadOnlyList<ImportRecipe> Recipes,
    IReadOnlyList<ImportRegistroRow> Registro,
    IReadOnlyList<ImportPurchase> Purchases,
    IReadOnlyList<ImportClosing> Closings,
    IReadOnlyList<ImportMovement> Movements,
    IReadOnlyList<ImportFixedCost> FixedCosts,
    IReadOnlyList<ImportShopping> Shopping,
    ImportBalances? Balances);

public sealed record StoreImportResult(
    int Supplies,
    int Recipes,
    int Sales,
    int Expenses,
    int Mermas,
    int Credits,
    int Closings,
    int Movements,
    int FixedCosts,
    int Shopping,
    IReadOnlyList<string> UnmatchedProducts,
    IReadOnlyList<string> Warnings);

public sealed record ImportStoreDataCommand(StoreImportRequest Data) : ICommand<StoreImportResult>;

internal sealed class ImportStoreDataValidator : IValidator<ImportStoreDataCommand>
{
    public IEnumerable<Error> Validate(ImportStoreDataCommand r)
    {
        var d = r.Data;
        if (d.Registro.Count > 30_000 || d.Purchases.Count > 10_000 || d.Supplies.Count > 1_000 || d.Recipes.Count > 10_000
            || d.Closings.Count > 3_000 || d.Movements.Count > 5_000 || d.Shopping.Count > 1_000 || d.FixedCosts.Count > 100)
        {
            yield return Error.Validation("data", "El archivo es demasiado grande.");
        }

        var texts = d.Supplies.Select(s => s.Name).Concat(d.Registro.Select(x => x.Product)).Concat(d.Purchases.Select(p => p.Product))
            .Concat(d.Shopping.Select(s => s.Name));
        if (texts.Any(t => string.IsNullOrWhiteSpace(t) || t.Length > 200))
        {
            yield return Error.Validation("data", "Hay filas sin nombre o con textos demasiado largos.");
        }

        var amounts = d.Registro.Select(x => x.Amount).Concat(d.Purchases.Select(p => p.Total)).Concat(d.Movements.Select(m => m.Amount));
        if (amounts.Any(a => a is < -1_000_000_000 or > 1_000_000_000))
        {
            yield return Error.Validation("data", "Hay valores fuera de rango.");
        }

        var dates = d.Registro.Select(x => x.Date).Concat(d.Purchases.Select(p => p.Date)).Concat(d.Closings.Select(c => c.Date))
            .Concat(d.Movements.Select(m => m.Date));
        if (dates.Any(x => x.Year is < 2020 or > 2100))
        {
            yield return StoreErrors.InvalidDate;
        }
    }
}

internal static class ImportText
{
    public static string Key(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var normalized = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        var space = false;
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (!space) { sb.Append(' '); }
                space = true;
                continue;
            }

            space = false;
            sb.Append(c);
        }

        return sb.ToString().Trim();
    }

    public static string Clip(string? text, int max) =>
        string.IsNullOrWhiteSpace(text) ? string.Empty : text.Trim().Length <= max ? text.Trim() : text.Trim()[..max];

    public static StorePayment? Payment(string? method) => Key(method) switch
    {
        "efectivo" or "fiado pagado" => StorePayment.Efectivo,
        "nequi" => StorePayment.Nequi,
        "llave nu" or "nu" or "cajita nu" => StorePayment.LlaveNu,
        "daviplata" => StorePayment.Daviplata,
        "tarjeta" or "tarjeta de credito" => StorePayment.Tarjeta,
        "mercado pago" => StorePayment.MercadoPago,
        "fiado" => StorePayment.Fiado,
        "trueque" => StorePayment.Trueque,
        "cruce de cuentas" => StorePayment.CruceDeCuentas,
        _ => null,
    };

    public static StoreAccount? Account(string? name) => Key(name) switch
    {
        "efectivo" => StoreAccount.Efectivo,
        "cajita nu" or "nu" or "nequi" or "llave nu" => StoreAccount.CajitaNu,
        "daviplata" => StoreAccount.Daviplata,
        "tarjeta" => StoreAccount.Tarjeta,
        "mercado pago" => StoreAccount.MercadoPago,
        _ => null,
    };

    public static ExpenseKind ExpenseKindFor(string? category) => Key(category) switch
    {
        "insumos" => ExpenseKind.Insumos,
        "servicios" => ExpenseKind.Servicios,
        "utensilios" => ExpenseKind.Utensilios,
        "otros gastos" => ExpenseKind.Otros,
        _ => ExpenseKind.Insumos,
    };

    public static OwnMovementKind MovementKind(string? note, StoreAccount? from, StoreAccount? to)
    {
        var n = Key(note);
        if (n.Contains("inversion", StringComparison.Ordinal))
        {
            return OwnMovementKind.PagoInversion;
        }

        if (n.Contains("sueldo", StringComparison.Ordinal) || n.Contains("salario", StringComparison.Ordinal))
        {
            return OwnMovementKind.Salario;
        }

        if (from is not null && to is not null)
        {
            return n.Contains("ajuste", StringComparison.Ordinal) ? OwnMovementKind.Ajuste : OwnMovementKind.Traslado;
        }

        if (n.Contains("faltante", StringComparison.Ordinal) || n.Contains("sobrante", StringComparison.Ordinal) || n.Contains("ajuste", StringComparison.Ordinal))
        {
            return OwnMovementKind.Ajuste;
        }

        if (n.Contains("prestamo", StringComparison.Ordinal) || n.Contains("devolucion", StringComparison.Ordinal))
        {
            return OwnMovementKind.Prestamo;
        }

        return to is not null ? OwnMovementKind.Aporte : OwnMovementKind.Retiro;
    }
}

internal sealed class ImportStoreDataHandler(
    IStoreRepository store,
    ISupplyRepository supplies,
    IProductRepository products,
    IClock clock,
    IBusinessSettings business,
    IUnitOfWork uow) : IRequestHandler<ImportStoreDataCommand, StoreImportResult>
{
    public async Task<Result<StoreImportResult>> Handle(ImportStoreDataCommand request, CancellationToken ct)
    {
        var d = request.Data;
        if (!d.Force && await store.AnySalesAsync(ct))
        {
            return StoreErrors.ImportNotEmpty;
        }

        var tz = business.TimeZone;
        var warnings = new List<string>();
        var now = clock.UtcNow;

        // Hora de cada fila: 8:00 a. m. + un minuto por fila, para conservar el orden del Registro.
        DateTimeOffset RowTime(DateOnly date, int index) => StoreTime.StartUtc(date, tz).AddHours(8).AddMinutes(Math.Min(index, 900));
        DateTimeOffset Noon(DateOnly date) => StoreTime.StartUtc(date, tz).AddHours(12);

        // ---- Insumos ----
        var supplyByKey = (await supplies.GetAllAsync(ct)).GroupBy(s => ImportText.Key(s.Name)).ToDictionary(g => g.Key, g => g.First());
        var countDate = d.Balances is { } b0 ? StoreTime.StartUtc(b0.Date, tz).AddHours(8) : now;
        foreach (var s in d.Supplies)
        {
            var key = ImportText.Key(s.Name);
            var packSize = s.PackSize > 0 ? s.PackSize : 1;
            if (!supplyByKey.TryGetValue(key, out var supply))
            {
                supply = new Supply(ImportText.Clip(s.Name, 120), ImportText.Clip(s.Unit, 20) is { Length: > 0 } u ? u : "und",
                    Math.Max(0, s.PackPrice), packSize, Math.Max(0, s.MinStock ?? 0));
                supplies.Add(supply);
                supplyByKey[key] = supply;
            }
            else
            {
                supply.Update(supply.Name, ImportText.Clip(s.Unit, 20) is { Length: > 0 } u ? u : supply.Unit, Math.Max(0, s.PackPrice), packSize,
                    Math.Max(0, s.MinStock ?? supply.MinStock));
            }

            if (s.Stock is { } stock)
            {
                supply.SetCount(stock, countDate);
            }
        }

        // ---- Productos del menú (por nombre) ----
        var menu = await products.GetAllAsync(onlyAvailable: false, ct);
        var productByKey = menu.GroupBy(p => ImportText.Key(p.Name)).ToDictionary(g => g.Key, g => g.First());
        var unmatched = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        Product? FindProduct(string name)
        {
            if (productByKey.TryGetValue(ImportText.Key(name), out var p))
            {
                return p;
            }

            unmatched.Add(name.Trim());
            return null;
        }

        // ---- Recetas ----
        var recipeCount = 0;
        foreach (var group in d.Recipes.Where(r => r.Quantity > 0).GroupBy(r => ImportText.Key(r.Product)))
        {
            var product = FindProduct(group.First().Product);
            if (product is null)
            {
                continue;
            }

            var items = new List<RecipeItem>();
            foreach (var r in group.GroupBy(r => ImportText.Key(r.Supply)))
            {
                if (supplyByKey.TryGetValue(r.Key, out var supply))
                {
                    items.Add(new RecipeItem(product.Id, supply.Id, r.Sum(x => x.Quantity)));
                }
                else
                {
                    warnings.Add($"Receta de {product.Name}: no existe el insumo «{r.First().Supply}».");
                }
            }

            await supplies.ReplaceRecipeAsync(product.Id, items, ct);
            recipeCount += items.Count;
        }

        // ---- Registro: ventas, gastos y mermas ----
        int sales = 0, expenses = 0, mermas = 0, credits = 0;
        var ordered = d.Registro.OrderBy(r => r.Date).ThenBy(r => r.Row).ToList();
        var indexInDay = 0;
        DateOnly? currentDay = null;
        DateTimeOffset? balancesAt = null;
        foreach (var row in ordered)
        {
            indexInDay = currentDay == row.Date ? indexInDay + 1 : 0;
            currentDay = row.Date;
            var at = RowTime(row.Date, indexInDay);
            if (d.Balances is { AfterRow: { } afterRow } && row.Row == afterRow)
            {
                balancesAt = at.AddSeconds(30);
            }

            var type = ImportText.Key(row.Type);
            var qty = row.Quantity <= 0 ? 1 : row.Quantity;
            if (type == "venta")
            {
                var payment = ImportText.Payment(row.Method);
                if (payment is null)
                {
                    warnings.Add($"Fila {row.Row}: método de pago «{row.Method}» desconocido; se tomó como efectivo.");
                    payment = StorePayment.Efectivo;
                }

                var customer = payment == StorePayment.Fiado ? (string.IsNullOrWhiteSpace(row.Note) ? "Sin nombre" : ImportText.Clip(row.Note, 80)) : ImportText.Clip(row.Note, 120);
                var sale = new Sale(at, SaleChannel.Local, payment.Value, customer, null);
                var product = FindProduct(row.Product);
                var units = (int)Math.Max(1, Math.Round(qty));
                var unitCost = row.Cost is { } cost && units > 0 ? cost / units : 0;
                sale.AddLine(product?.Id, ImportText.Clip(product?.Name ?? row.Product, 120), ImportText.Clip(product?.Category?.Name ?? row.Category, 60),
                    units, row.Amount, product?.Price ?? (units == 0 ? row.Amount : row.Amount / units), Math.Round(unitCost, 2));
                store.AddSale(sale);
                sales++;
                if (payment == StorePayment.Fiado)
                {
                    store.AddCredit(new CreditEntry(customer, CreditKind.Cargo, row.Amount, at, null, ImportText.Clip($"{units} {row.Product}", 200), sale.Id));
                    credits++;
                }
            }
            else if (type == "gasto")
            {
                var paid = ImportText.Payment(row.Method) ?? StorePayment.Efectivo;
                var expense = new Expense(at, null, null, ImportText.ExpenseKindFor(row.Category), paid, ImportText.Clip(row.Note, 200));
                supplyByKey.TryGetValue(ImportText.Key(row.Product), out var supply);
                expense.AddLine(ImportText.Clip(row.Product, 120), supply?.Id, qty, qty == 0 ? row.Amount : Math.Round(row.Amount / qty, 2));
                store.AddExpense(expense);
                expenses++;
            }
            else if (type == "merma")
            {
                if (supplyByKey.TryGetValue(ImportText.Key(row.Product), out var supply))
                {
                    supplies.AddMovement(new StockMovement(supply.Id, StockMovementKind.Merma, qty, at, ImportText.Clip(row.Note, 200)));
                    mermas++;
                }
                else
                {
                    warnings.Add($"Fila {row.Row}: merma de «{row.Product}» sin insumo con ese nombre; no se importó.");
                }
            }
        }

        // ---- Compras con factura: solo la inversión inicial (las diarias ya vienen en el Registro) ----
        foreach (var invoice in d.Purchases.Where(p => ImportText.Key(p.Type).StartsWith("inversion", StringComparison.Ordinal))
                     .GroupBy(p => (p.Date, Key: ImportText.Key(p.Supplier) + "|" + ImportText.Key(p.Invoice))))
        {
            var first = invoice.First();
            var expense = new Expense(Noon(first.Date), ImportText.Clip(first.Supplier, 120), ImportText.Clip(first.Invoice, 60), ExpenseKind.InversionInicial,
                ImportText.Payment(first.PaidWith) ?? StorePayment.CruceDeCuentas, "Importado del Excel (Compras)");
            foreach (var line in invoice)
            {
                supplyByKey.TryGetValue(ImportText.Key(line.Product), out var supply);
                var q = line.Quantity <= 0 ? 1 : line.Quantity;
                expense.AddLine(ImportText.Clip(line.Product, 120), supply?.Id, q, line.UnitPrice > 0 ? line.UnitPrice : Math.Round(line.Total / q, 2));
            }

            store.AddExpense(expense);
            expenses++;
        }

        // ---- Cierres ----
        var closings = 0;
        foreach (var c in d.Closings.GroupBy(c => c.Date).Select(g => g.Last()))
        {
            var existing = await store.GetClosingAsync(c.Date, ct);
            if (existing is null)
            {
                store.AddClosing(new CashClosing(c.Date, Math.Max(0, c.Base), c.Counted, ImportText.Clip(c.Note, 200)));
            }
            else
            {
                existing.Update(Math.Max(0, c.Base), c.Counted, ImportText.Clip(c.Note, 200));
            }

            closings++;
        }

        // ---- Movimientos propios ----
        foreach (var m in d.Movements.Where(m => m.Amount > 0))
        {
            var from = ImportText.Account(m.From);
            var to = ImportText.Account(m.To);
            if (from is null && to is null)
            {
                warnings.Add($"Movimiento del {m.Date:dd/MM/yyyy} sin cuenta; no se importó.");
                continue;
            }

            store.AddOwnMovement(new OwnMovement(Noon(m.Date), ImportText.MovementKind(m.Note, from, to), from, to, m.Amount, ImportText.Clip(m.Note, 200)));
        }

        // ---- Gastos fijos y lista de compras ----
        var existingCosts = (await store.GetFixedCostsAsync(ct)).Select(c => ImportText.Key(c.Concept)).ToHashSet();
        var fixedCosts = 0;
        foreach (var f in d.FixedCosts.Where(f => f.Amount > 0 && !existingCosts.Contains(ImportText.Key(f.Concept))))
        {
            store.AddFixedCost(new FixedCost(ImportText.Clip(f.Concept, 80), f.Amount, Math.Clamp(f.EveryDays, 1, 365)));
            fixedCosts++;
        }

        var shopping = 0;
        foreach (var s in d.Shopping)
        {
            supplyByKey.TryGetValue(ImportText.Key(s.Name), out var supply);
            var item = new ShoppingItem(ImportText.Clip(s.Name, 120), ImportText.Clip(s.Purpose, 120), ImportText.Clip(s.Quantity, 40), Math.Max(0, s.Estimated),
                ImportText.Clip(s.Note, 200), supply?.Id);
            item.MarkBought(s.Bought, s.Real);
            store.AddShopping(item);
            shopping++;
        }

        // ---- Saldos de partida y fecha de inicio ----
        var settings = await store.GetSettingsAsync(ct);
        if (d.Balances is { } bal)
        {
            settings.SetBalances(balancesAt ?? StoreTime.StartUtc(bal.Date.AddDays(1), tz), bal.Cash, bal.Nu);
            if (bal.NuYieldPercent is { } y and > 0 and < 100)
            {
                settings.Update(settings.MonthlySalesGoal, settings.MonthlySalaryGoal, settings.InitialInvestment, settings.InvestmentSharePercent,
                    settings.BusinessStartDate, settings.FoodTargetMargin, settings.OtherTargetMargin, y, settings.RestDay);
            }
        }

        if (settings.BusinessStartDate is null && ordered.Count > 0)
        {
            settings.Update(settings.MonthlySalesGoal, settings.MonthlySalaryGoal, settings.InitialInvestment, settings.InvestmentSharePercent,
                ordered[0].Date, settings.FoodTargetMargin, settings.OtherTargetMargin, settings.NuAnnualYieldPercent, settings.RestDay);
        }

        await uow.SaveChangesAsync(ct);
        return new StoreImportResult(d.Supplies.Count, recipeCount, sales, expenses, mermas, credits, closings, d.Movements.Count(m => m.Amount > 0),
            fixedCosts, shopping, unmatched.ToList(), warnings.Take(50).ToList());
    }
}
