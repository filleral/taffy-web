using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;

namespace Taffy.Application.Features.Store;

// Hojas "Panel", "Resumen Diario", "Análisis", "Proyecciones", "Metas", "Inversión" y "Por comprar".

// =====================================================================
//  Metas y configuración
// =====================================================================

public sealed record FixedCostDto(Guid Id, string Concept, decimal Amount, int EveryDays, decimal Monthly);

public sealed record StoreSettingsDto(
    decimal MonthlySalesGoal,
    decimal MonthlySalaryGoal,
    decimal InitialInvestment,
    decimal InvestmentSharePercent,
    DateOnly? BusinessStartDate,
    decimal FoodTargetMargin,
    decimal OtherTargetMargin,
    decimal NuAnnualYieldPercent,
    DayOfWeek RestDay,
    IReadOnlyList<FixedCostDto> FixedCosts,
    decimal FixedMonthly);

public sealed record GetStoreSettingsQuery : IQuery<StoreSettingsDto>;

internal sealed class GetStoreSettingsHandler(IStoreRepository store) : IRequestHandler<GetStoreSettingsQuery, StoreSettingsDto>
{
    public async Task<Result<StoreSettingsDto>> Handle(GetStoreSettingsQuery request, CancellationToken cancellationToken)
    {
        var s = await store.GetSettingsAsync(cancellationToken);
        var costs = (await store.GetFixedCostsAsync(cancellationToken))
            .OrderBy(c => c.Concept).Select(c => new FixedCostDto(c.Id, c.Concept, c.Amount, c.EveryDays, c.Monthly)).ToList();
        return new StoreSettingsDto(s.MonthlySalesGoal, s.MonthlySalaryGoal, s.InitialInvestment, s.InvestmentSharePercent, s.BusinessStartDate,
            s.FoodTargetMargin, s.OtherTargetMargin, s.NuAnnualYieldPercent, s.RestDay, costs, costs.Sum(c => c.Monthly));
    }
}

public sealed record UpdateStoreSettingsCommand(
    decimal MonthlySalesGoal,
    decimal MonthlySalaryGoal,
    decimal InitialInvestment,
    decimal InvestmentSharePercent,
    DateOnly? BusinessStartDate,
    decimal FoodTargetMargin,
    decimal OtherTargetMargin,
    decimal NuAnnualYieldPercent,
    DayOfWeek RestDay) : ICommand<Unit>;

internal sealed class UpdateStoreSettingsValidator : IValidator<UpdateStoreSettingsCommand>
{
    public IEnumerable<Error> Validate(UpdateStoreSettingsCommand r)
    {
        foreach (var e in StoreRules.Money(r.MonthlySalesGoal, "monthlySalesGoal", allowZero: true)) { yield return e; }
        foreach (var e in StoreRules.Money(r.MonthlySalaryGoal, "monthlySalaryGoal", allowZero: true)) { yield return e; }
        foreach (var e in StoreRules.Money(r.InitialInvestment, "initialInvestment", allowZero: true)) { yield return e; }
        foreach (var e in StoreRules.Date(r.BusinessStartDate)) { yield return e; }
        if (r.InvestmentSharePercent is < 0 or > 100 || r.FoodTargetMargin is < 0 or > 95 || r.OtherTargetMargin is < 0 or > 95
            || r.NuAnnualYieldPercent is < 0 or > 100 || !Enum.IsDefined(r.RestDay))
        {
            yield return Error.Validation("percent", "Revisa los porcentajes.");
        }
    }
}

internal sealed class UpdateStoreSettingsHandler(IStoreRepository store, IUnitOfWork uow) : IRequestHandler<UpdateStoreSettingsCommand, Unit>
{
    public async Task<Result<Unit>> Handle(UpdateStoreSettingsCommand r, CancellationToken cancellationToken)
    {
        var s = await store.GetSettingsAsync(cancellationToken);
        s.Update(r.MonthlySalesGoal, r.MonthlySalaryGoal, r.InitialInvestment, r.InvestmentSharePercent, r.BusinessStartDate,
            r.FoodTargetMargin, r.OtherTargetMargin, r.NuAnnualYieldPercent, r.RestDay);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record UpsertFixedCostCommand(Guid? Id, string Concept, decimal Amount, int EveryDays) : ICommand<Guid>;

internal sealed class UpsertFixedCostValidator : IValidator<UpsertFixedCostCommand>
{
    public IEnumerable<Error> Validate(UpsertFixedCostCommand r)
    {
        foreach (var e in StoreRules.Text(r.Concept, "concept", 80, required: true)) { yield return e; }
        foreach (var e in StoreRules.Money(r.Amount, "amount")) { yield return e; }
        if (r.EveryDays is < 1 or > 365)
        {
            yield return Error.Validation("everyDays", "Cada cuántos días: entre 1 y 365.");
        }
    }
}

internal sealed class UpsertFixedCostHandler(IStoreRepository store, IUnitOfWork uow) : IRequestHandler<UpsertFixedCostCommand, Guid>
{
    public async Task<Result<Guid>> Handle(UpsertFixedCostCommand r, CancellationToken cancellationToken)
    {
        FixedCost? cost;
        if (r.Id is { } id)
        {
            cost = await store.GetFixedCostAsync(id, cancellationToken);
            if (cost is null)
            {
                return StoreErrors.FixedCostNotFound;
            }

            cost.Update(r.Concept, r.Amount, r.EveryDays);
        }
        else
        {
            cost = new FixedCost(r.Concept, r.Amount, r.EveryDays);
            store.AddFixedCost(cost);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return cost.Id;
    }
}

public sealed record DeleteFixedCostCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteFixedCostHandler(IStoreRepository store, IUnitOfWork uow) : IRequestHandler<DeleteFixedCostCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteFixedCostCommand request, CancellationToken cancellationToken)
    {
        var cost = await store.GetFixedCostAsync(request.Id, cancellationToken);
        if (cost is null)
        {
            return StoreErrors.FixedCostNotFound;
        }

        store.RemoveFixedCost(cost);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

// =====================================================================
//  Por comprar
// =====================================================================

public sealed record ShoppingItemDto(Guid Id, string Name, string? Purpose, string? Quantity, decimal EstimatedPrice, decimal? RealPrice, bool Bought,
    string? Note, Guid? SupplyId);

public sealed record ShoppingSuggestionDto(Guid SupplyId, string Name, string Unit, decimal Stock, decimal MinStock, decimal PackPrice);

public sealed record ShoppingListDto(IReadOnlyList<ShoppingItemDto> Items, IReadOnlyList<ShoppingSuggestionDto> Suggestions, decimal EstimatedTotal);

public sealed record GetShoppingListQuery : IQuery<ShoppingListDto>;

internal sealed class GetShoppingListHandler(IStoreRepository store, ISupplyRepository supplies) : IRequestHandler<GetShoppingListQuery, ShoppingListDto>
{
    public async Task<Result<ShoppingListDto>> Handle(GetShoppingListQuery request, CancellationToken cancellationToken)
    {
        var items = await store.GetShoppingAsync(cancellationToken);
        var onList = items.Where(i => !i.Bought && i.SupplyId is not null).Select(i => i.SupplyId!.Value).ToHashSet();
        var suggestions = (await supplies.GetAllAsync(cancellationToken))
            .Where(s => s.NeedsRestock && !onList.Contains(s.Id) && (s.MinStock > 0 || s.LastCountAt is not null))
            .OrderBy(s => s.Name)
            .Select(s => new ShoppingSuggestionDto(s.Id, s.Name, s.Unit, s.Stock, s.MinStock, s.PackPrice))
            .ToList();
        var dto = items.OrderBy(i => i.Bought).ThenBy(i => i.Name)
            .Select(i => new ShoppingItemDto(i.Id, i.Name, i.Purpose, i.QuantityText, i.EstimatedPrice, i.RealPrice, i.Bought, i.Note, i.SupplyId))
            .ToList();
        return new ShoppingListDto(dto, suggestions, dto.Where(i => !i.Bought).Sum(i => i.EstimatedPrice));
    }
}

public sealed record UpsertShoppingItemCommand(Guid? Id, string Name, string? Purpose, string? Quantity, decimal EstimatedPrice, string? Note,
    Guid? SupplyId = null) : ICommand<Guid>;

internal sealed class UpsertShoppingItemValidator : IValidator<UpsertShoppingItemCommand>
{
    public IEnumerable<Error> Validate(UpsertShoppingItemCommand r)
    {
        foreach (var e in StoreRules.Text(r.Name, "name", 120, required: true)) { yield return e; }
        foreach (var e in StoreRules.Text(r.Purpose, "purpose", 120)) { yield return e; }
        foreach (var e in StoreRules.Text(r.Quantity, "quantity", 40)) { yield return e; }
        foreach (var e in StoreRules.Text(r.Note, "note", 200)) { yield return e; }
        foreach (var e in StoreRules.Money(r.EstimatedPrice, "estimatedPrice", allowZero: true)) { yield return e; }
    }
}

internal sealed class UpsertShoppingItemHandler(IStoreRepository store, IUnitOfWork uow) : IRequestHandler<UpsertShoppingItemCommand, Guid>
{
    public async Task<Result<Guid>> Handle(UpsertShoppingItemCommand r, CancellationToken cancellationToken)
    {
        ShoppingItem? item;
        if (r.Id is { } id)
        {
            item = await store.GetShoppingItemAsync(id, cancellationToken);
            if (item is null)
            {
                return StoreErrors.ShoppingNotFound;
            }

            item.Update(r.Name, r.Purpose, r.Quantity, r.EstimatedPrice, r.Note);
        }
        else
        {
            item = new ShoppingItem(r.Name, r.Purpose, r.Quantity, r.EstimatedPrice, r.Note, r.SupplyId);
            store.AddShopping(item);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return item.Id;
    }
}

public sealed record MarkShoppingItemCommand(Guid Id, bool Bought, decimal? RealPrice) : ICommand<Unit>;

internal sealed class MarkShoppingItemHandler(IStoreRepository store, IUnitOfWork uow) : IRequestHandler<MarkShoppingItemCommand, Unit>
{
    public async Task<Result<Unit>> Handle(MarkShoppingItemCommand request, CancellationToken cancellationToken)
    {
        var item = await store.GetShoppingItemAsync(request.Id, cancellationToken);
        if (item is null)
        {
            return StoreErrors.ShoppingNotFound;
        }

        item.MarkBought(request.Bought, request.RealPrice is >= 0 and < 1_000_000_000 ? request.RealPrice : null);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

/// <summary>Borra un ítem, o todos los ya comprados si Id es null.</summary>
public sealed record DeleteShoppingItemCommand(Guid? Id) : ICommand<Unit>;

internal sealed class DeleteShoppingItemHandler(IStoreRepository store, IUnitOfWork uow) : IRequestHandler<DeleteShoppingItemCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteShoppingItemCommand request, CancellationToken cancellationToken)
    {
        if (request.Id is { } id)
        {
            var item = await store.GetShoppingItemAsync(id, cancellationToken);
            if (item is null)
            {
                return StoreErrors.ShoppingNotFound;
            }

            store.RemoveShopping(item);
        }
        else
        {
            foreach (var bought in (await store.GetShoppingAsync(cancellationToken)).Where(i => i.Bought))
            {
                store.RemoveShopping(bought);
            }
        }

        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

// =====================================================================
//  Panel de la tienda (KPIs, resumen diario, proyección, análisis, inversión)
// =====================================================================

public sealed record PeriodStatsDto(decimal Sales, decimal Expenses, decimal Profit, decimal GrossProfit, int Count, decimal AverageTicket, decimal Margin);

public sealed record DailyRowDto(DateOnly Date, string Day, bool IsRestDay, decimal Sales, decimal Expenses, decimal Profit, decimal Margin,
    decimal Cash, decimal Digital, decimal Fiado, int Count, decimal AverageTicket, decimal CumulativeProfit);

public sealed record ProjectionDto(
    int DaysWithSales,
    int RemainingWorkDays,
    int MonthWorkDays,
    decimal AverageSalesPerDay,
    decimal AverageExpensesPerDay,
    decimal FixedMonthly,
    decimal ProjectedSales,
    decimal ProjectedExpenses,
    decimal ProjectedProfit,
    decimal ProjectedSalesRecommended,
    decimal ProjectedProfitRecommended,
    decimal FullMonthSales,
    decimal FullMonthProfit,
    decimal SalesGoal,
    decimal GoalPercent,
    decimal ProjectedGoalPercent,
    decimal ProjectedToInvestment,
    decimal ProjectedSalary);

public sealed record InvestmentDto(
    decimal Initial,
    decimal ProfitSinceStart,
    decimal Recovered,
    decimal Left,
    decimal PercentRecovered,
    decimal SalaryEarned,
    decimal SalaryPaid,
    decimal SalaryPending,
    decimal SalaryGoal,
    int? EstimatedDaysToRecover,
    decimal SharePercent,
    decimal InvestmentPaid);

public sealed record WeekdayDto(string Day, decimal Sales, int DaysWorked, decimal Average, decimal Profit);

public sealed record ProductSalesDto(string Name, int Units, decimal Sales, decimal Profit);

public sealed record NamedTotalDto(string Name, decimal Total, int Count);

public sealed record AlertDto(string Level, string Title, string Detail, string? Link);

public sealed record StorePanelDto(
    DateOnly Today,
    DateOnly MonthStart,
    PeriodStatsDto TodayStats,
    PeriodStatsDto MonthStats,
    IReadOnlyList<DailyRowDto> Days,
    ProjectionDto Projection,
    InvestmentDto Investment,
    IReadOnlyList<WeekdayDto> Weekdays,
    string? BestDay,
    IReadOnlyList<ProductSalesDto> TopProducts,
    IReadOnlyList<NamedTotalDto> ByPayment,
    IReadOnlyList<NamedTotalDto> ByCategory,
    decimal CreditsOwed,
    IReadOnlyList<AlertDto> Alerts);

/// <summary>Panel del mes. Month = cualquier día del mes a ver (por defecto hoy).</summary>
public sealed record GetStorePanelQuery(DateOnly? Month) : IQuery<StorePanelDto>;

internal sealed class GetStorePanelHandler(
    IStoreRepository store,
    ISupplyRepository supplies,
    IProductRepository products,
    IClock clock,
    IBusinessSettings business) : IRequestHandler<GetStorePanelQuery, StorePanelDto>
{
    private const int AnalysisDays = 120;

    public async Task<Result<StorePanelDto>> Handle(GetStorePanelQuery request, CancellationToken ct)
    {
        var tz = business.TimeZone;
        var now = clock.UtcNow;
        var today = StoreTime.Today(now, tz);
        var monthStart = StoreTime.MonthStart(request.Month ?? today);
        var monthEnd = StoreTime.MonthEnd(monthStart);
        var isCurrentMonth = today >= monthStart && today <= monthEnd;
        var lastDay = isCurrentMonth ? today : monthEnd;
        var settings = await store.GetSettingsAsync(ct);
        var fixedMonthly = (await store.GetFixedCostsAsync(ct)).Sum(c => c.Monthly);

        // Datos del mes y de la ventana de análisis.
        var analysisFrom = lastDay.AddDays(-AnalysisDays) < monthStart ? lastDay.AddDays(-AnalysisDays) : monthStart;
        var (wFrom, wTo) = StoreTime.Range(analysisFrom, lastDay, tz);
        var windowSales = (await store.GetSalesAsync(wFrom, wTo, ct)).Where(s => !s.IsVoided).ToList();
        var windowExpenses = (await store.GetExpensesAsync(wFrom, wTo, ct)).Where(e => e.Kind != ExpenseKind.InversionInicial).ToList();

        DateOnly Local(DateTimeOffset at) => StoreTime.LocalDate(at, tz);
        var salesByDay = windowSales.GroupBy(s => Local(s.At)).ToDictionary(g => g.Key, g => g.ToList());
        var expensesByDay = windowExpenses.GroupBy(e => Local(e.At)).ToDictionary(g => g.Key, g => g.Sum(e => e.Total));

        var monthSales = windowSales.Where(s => Local(s.At) >= monthStart && Local(s.At) <= monthEnd).ToList();
        var monthExpenses = windowExpenses.Where(e => Local(e.At) >= monthStart && Local(e.At) <= monthEnd).ToList();

        // ---- Resumen diario ----
        var days = new List<DailyRowDto>();
        decimal cumulative = 0;
        for (var d = monthStart; d <= lastDay; d = d.AddDays(1))
        {
            var list = salesByDay.GetValueOrDefault(d) ?? [];
            var sales = list.Sum(s => s.Total);
            var exp = expensesByDay.GetValueOrDefault(d);
            var profit = sales - exp;
            cumulative += profit;
            var cash = list.Where(s => s.Payment == StorePayment.Efectivo).Sum(s => s.Total);
            var fiado = list.Where(s => s.Payment == StorePayment.Fiado).Sum(s => s.Total);
            days.Add(new DailyRowDto(d, StoreTime.DayName(d.DayOfWeek), d.DayOfWeek == settings.RestDay, sales, exp, profit,
                StoreMath.Margin(sales, sales - profit), cash, sales - cash - fiado, fiado, list.Count,
                list.Count == 0 ? 0 : Math.Round(sales / list.Count, 0), cumulative));
        }

        var todaySales = salesByDay.GetValueOrDefault(today) ?? [];
        var todayStats = Stats(isCurrentMonth ? todaySales : [], isCurrentMonth ? expensesByDay.GetValueOrDefault(today) : 0);
        var monthStats = Stats(monthSales, monthExpenses.Sum(e => e.Total));

        // ---- Proyección ----
        var daysWithSales = days.Count(d => d.Count > 0);
        var remaining = isCurrentMonth ? StoreTime.WorkDays(today.AddDays(1), monthEnd, settings.RestDay) : 0;
        var monthWorkDays = StoreTime.WorkDays(monthStart, monthEnd, settings.RestDay);
        var serviceExpenses = monthExpenses.Where(e => e.Kind == ExpenseKind.Servicios).Sum(e => e.Total);
        var variableExpenses = monthStats.Expenses - serviceExpenses;
        var projSales = StoreMath.Project(monthStats.Sales, daysWithSales, remaining);
        var projVariable = StoreMath.Project(variableExpenses, daysWithSales, remaining);
        var projFixed = Math.Max(serviceExpenses, fixedMonthly);
        var projProfit = projSales - projVariable - projFixed;
        var ratio = await RecommendedRatioAsync(monthSales, settings, ct);
        var projSalesRec = Math.Round(projSales * ratio, 0);
        var avgSales = daysWithSales == 0 ? 0 : Math.Round(monthStats.Sales / daysWithSales, 0);
        var avgExpenses = daysWithSales == 0 ? 0 : Math.Round(variableExpenses / daysWithSales, 0);
        var fullSales = avgSales * monthWorkDays;
        var fullProfit = fullSales - (avgExpenses * monthWorkDays) - projFixed;

        // ---- Inversión y salario ----
        var startDate = settings.BusinessStartDate ?? (await FirstSaleDateAsync(ct)) ?? today;
        var totals = await store.GetTotalsAsync(StoreTime.StartUtc(startDate, tz), StoreTime.StartUtc(today.AddDays(1), tz), ct);
        var investment = settings.InitialInvestment > 0 ? settings.InitialInvestment : totals.Investment;
        var profitSinceStart = totals.Sales - totals.Expenses;
        var (recovered, salaryEarned) = StoreMath.SplitProfit(profitSinceStart, investment, settings.InvestmentSharePercent);
        var left = Math.Max(0, investment - recovered);
        var workedDays = Math.Max(1, StoreTime.WorkDays(startDate, today, settings.RestDay));
        var dailyToInvestment = profitSinceStart <= 0 ? 0 : profitSinceStart / workedDays * settings.InvestmentSharePercent / 100m;
        int? daysToRecover = left == 0 ? 0 : dailyToInvestment > 0 ? (int)Math.Ceiling(left / dailyToInvestment) : null;
        var profitBeforeMonth = profitSinceStart - (isCurrentMonth ? monthStats.Profit : 0);
        var leftAtMonthStart = Math.Max(0, investment - StoreMath.SplitProfit(profitBeforeMonth, investment, settings.InvestmentSharePercent).ToInvestment);
        var (projToInv, projSalary) = StoreMath.SplitProfit(projProfit, leftAtMonthStart, settings.InvestmentSharePercent);
        var investmentDto = new InvestmentDto(investment, profitSinceStart, recovered, left,
            investment <= 0 ? 100 : Math.Round(recovered / investment * 100, 1), salaryEarned, totals.SalaryPaid, salaryEarned - totals.SalaryPaid,
            settings.MonthlySalaryGoal, daysToRecover, settings.InvestmentSharePercent, totals.InvestmentPaid);

        var projection = new ProjectionDto(daysWithSales, remaining, monthWorkDays, avgSales, avgExpenses, fixedMonthly, projSales,
            projVariable + projFixed, projProfit, projSalesRec, projProfit + (projSalesRec - projSales), fullSales, fullProfit,
            settings.MonthlySalesGoal, Percent(monthStats.Sales, settings.MonthlySalesGoal), Percent(projSales, settings.MonthlySalesGoal),
            projToInv, projSalary);

        // ---- Análisis por día de la semana ----
        var weekdays = salesByDay
            .GroupBy(kv => kv.Key.DayOfWeek)
            .Select(g => new
            {
                Day = g.Key,
                Sales = g.Sum(kv => kv.Value.Sum(s => s.Total)),
                Worked = g.Count(),
                Profit = g.Sum(kv => kv.Value.Sum(s => s.Total) - expensesByDay.GetValueOrDefault(kv.Key)),
            })
            .ToDictionary(x => x.Day);
        var weekdayRows = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday }
            .Select(d => weekdays.TryGetValue(d, out var w)
                ? new WeekdayDto(StoreTime.DayName(d), w.Sales, w.Worked, Math.Round(w.Sales / w.Worked, 0), w.Profit)
                : new WeekdayDto(StoreTime.DayName(d), 0, 0, 0, 0))
            .ToList();
        var best = weekdayRows.Where(w => w.DaysWorked > 0).OrderByDescending(w => w.Average).FirstOrDefault()?.Day;

        // ---- Productos, métodos y categorías (del mes) ----
        var lines = monthSales.SelectMany(s => s.Lines).ToList();
        var top = lines.GroupBy(l => l.ProductName)
            .Select(g => new ProductSalesDto(g.Key, g.Sum(l => l.Quantity), g.Sum(l => l.Amount), Math.Round(g.Sum(l => l.Amount - (l.UnitCost * l.Quantity)), 0)))
            .OrderByDescending(p => p.Sales).Take(15).ToList();
        var byPayment = monthSales.GroupBy(s => s.Payment)
            .Select(g => new NamedTotalDto(StoreMath.PaymentLabel(g.Key), g.Sum(s => s.Total), g.Count()))
            .OrderByDescending(x => x.Total).ToList();
        var byCategory = lines.GroupBy(l => string.IsNullOrEmpty(l.Category) ? "Otros" : l.Category)
            .Select(g => new NamedTotalDto(g.Key, g.Sum(l => l.Amount), g.Sum(l => l.Quantity)))
            .OrderByDescending(x => x.Total).ToList();

        // ---- Fiados y alertas ----
        var credits = await store.GetCreditsAsync(ct);
        var owedByCustomer = credits.GroupBy(c => c.Customer.Trim().ToUpperInvariant())
            .Select(g => new
            {
                Name = g.First().Customer,
                Balance = g.Sum(c => c.Kind == CreditKind.Cargo ? c.Amount : -c.Amount),
                Days = StoreMath.OldestUnpaidDays(g, today, tz),
            })
            .Where(x => x.Balance > 0).ToList();
        var alerts = await BuildAlertsAsync(today, isCurrentMonth, projection, owedByCustomer.Select(x => (x.Name, x.Balance, x.Days)).ToList(),
            todaySales.Count > 0 || salesByDay.ContainsKey(today.AddDays(-1)), ct);

        return new StorePanelDto(today, monthStart, todayStats, monthStats, days, projection, investmentDto, weekdayRows, best, top, byPayment,
            byCategory, owedByCustomer.Sum(x => x.Balance), alerts);
    }

    private static decimal Percent(decimal value, decimal goal) => goal <= 0 ? 0 : Math.Round(value / goal * 100, 1);

    private static PeriodStatsDto Stats(List<Sale> sales, decimal expenses)
    {
        var total = sales.Sum(s => s.Total);
        var cost = sales.Sum(s => s.Cost);
        var profit = total - expenses;
        return new PeriodStatsDto(total, expenses, profit, Math.Round(total - cost, 0), sales.Count,
            sales.Count == 0 ? 0 : Math.Round(total / sales.Count, 0), StoreMath.Margin(total, total - profit));
    }

    private async Task<DateOnly?> FirstSaleDateAsync(CancellationToken ct)
    {
        var sales = await store.GetSalesAsync(DateTimeOffset.UnixEpoch, clock.UtcNow.AddMinutes(1), ct);
        return sales.Count == 0 ? null : StoreTime.LocalDate(sales.Min(s => s.At), business.TimeZone);
    }

    /// <summary>Cuánto más se vendería con los precios recomendados (mismas unidades). Nunca baja precios.</summary>
    private async Task<decimal> RecommendedRatioAsync(IReadOnlyList<Sale> monthSales, StoreSettings settings, CancellationToken ct)
    {
        var lines = monthSales.SelectMany(s => s.Lines).Where(l => l.ProductId is not null).ToList();
        var total = monthSales.Sum(s => s.Total);
        if (lines.Count == 0 || total <= 0)
        {
            return 1;
        }

        var ids = lines.Select(l => l.ProductId!.Value).Distinct().ToList();
        var productById = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);
        var recipes = await supplies.GetRecipesAsync(ids, ct);
        var supplyById = (await supplies.GetByIdsAsync(recipes.Select(r => r.SupplyId).Distinct().ToList(), ct)).ToDictionary(s => s.Id);
        var byProduct = recipes.GroupBy(r => r.ProductId).ToDictionary(g => g.Key, g => g.ToList());

        decimal extra = 0;
        foreach (var line in lines)
        {
            if (!productById.TryGetValue(line.ProductId!.Value, out var p) || !byProduct.TryGetValue(p.Id, out var recipe))
            {
                continue;
            }

            var recommended = StoreMath.RecommendedPrice(StoreMath.RecipeCost(recipe, supplyById), StoreMath.TargetMargin(p.Category?.Icon, settings));
            var unitCharged = line.Quantity == 0 ? 0 : line.Amount / line.Quantity;
            if (recommended > unitCharged)
            {
                extra += (recommended - unitCharged) * line.Quantity;
            }
        }

        return (total + extra) / total;
    }

    private async Task<IReadOnlyList<AlertDto>> BuildAlertsAsync(DateOnly today, bool isCurrentMonth, ProjectionDto projection,
        IReadOnlyList<(string Name, decimal Balance, int? Days)> owing, bool checkClosing, CancellationToken ct)
    {
        var alerts = new List<AlertDto>();
        var low = (await supplies.GetAllAsync(ct)).Where(s => s.NeedsRestock && (s.MinStock > 0 || s.LastCountAt is not null)).ToList();
        if (low.Count > 0)
        {
            alerts.Add(new AlertDto("warn", $"Comprar ya: {low.Count} insumo(s)",
                string.Join(", ", low.Take(4).Select(s => s.Name)) + (low.Count > 4 ? "…" : ""), "/admin/tienda/insumos"));
        }

        var late = owing.Where(o => o.Days >= 8).OrderByDescending(o => o.Days).ToList();
        if (late.Count > 0)
        {
            alerts.Add(new AlertDto("danger", $"Fiados de más de una semana: {late.Count}",
                string.Join(", ", late.Take(3).Select(o => $"{o.Name} ({o.Days} días)")), "/admin/tienda/fiados"));
        }

        var outOfStock = (await products.GetAllAsync(onlyAvailable: false, ct)).Where(p => p.Stock == 0).ToList();
        if (outOfStock.Count > 0)
        {
            alerts.Add(new AlertDto("warn", $"Platos agotados: {outOfStock.Count}", string.Join(", ", outOfStock.Take(4).Select(p => p.Name)), "/admin/productos"));
        }

        if (checkClosing && await store.GetClosingAsync(today.AddDays(-1), ct) is null)
        {
            var (from, to) = StoreTime.Range(today.AddDays(-1), today.AddDays(-1), business.TimeZone);
            if ((await store.GetSalesAsync(from, to, ct)).Any(s => !s.IsVoided))
            {
                alerts.Add(new AlertDto("info", "Falta el cierre de caja de ayer", "Cuenta el efectivo y guárdalo para saber si cuadra.", "/admin/tienda/cierre"));
            }
        }

        if (isCurrentMonth && projection.SalesGoal > 0 && projection.DaysWithSales >= 3)
        {
            alerts.Add(projection.ProjectedGoalPercent >= 100
                ? new AlertDto("ok", "Vas para cumplir la meta del mes", $"Proyección: {projection.ProjectedGoalPercent}% de la meta.", null)
                : new AlertDto("info", "A este ritmo no llegas a la meta", $"Proyección: {projection.ProjectedGoalPercent}% de la meta.", null));
        }

        return alerts;
    }
}
