using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;

namespace Taffy.Application.Features.Store;

// Hojas "Compras", "Por cobrar", "Cierre" y "Saldos".

// =====================================================================
//  Compras y gastos
// =====================================================================

public sealed record ExpenseLineRequest(string Description, Guid? SupplyId, decimal Quantity, decimal UnitPrice);

public sealed record CreateExpenseRequest(
    DateOnly? Date,
    string? Supplier,
    string? Invoice,
    ExpenseKind Kind,
    StorePayment PaidWith,
    string? Note,
    IReadOnlyList<ExpenseLineRequest> Lines);

public sealed record ExpenseLineDto(string Description, Guid? SupplyId, decimal Quantity, decimal UnitPrice, decimal Total);

public sealed record ExpenseDto(
    Guid Id,
    DateTimeOffset At,
    string? Supplier,
    string? Invoice,
    ExpenseKind Kind,
    StorePayment PaidWith,
    string PaidWithLabel,
    string? Note,
    decimal Total,
    IReadOnlyList<ExpenseLineDto> Lines);

internal static class ExpenseMapping
{
    public static ExpenseDto ToDto(this Expense e) => new(e.Id, e.At, e.Supplier, e.Invoice, e.Kind, e.PaidWith, StoreMath.PaymentLabel(e.PaidWith),
        e.Note, e.Total, e.Lines.Select(l => new ExpenseLineDto(l.Description, l.SupplyId, l.Quantity, l.UnitPrice, l.Total)).ToList());
}

public sealed record CreateExpenseCommand(CreateExpenseRequest Data) : ICommand<ExpenseDto>;

internal sealed class CreateExpenseValidator : IValidator<CreateExpenseCommand>
{
    public IEnumerable<Error> Validate(CreateExpenseCommand r)
    {
        var d = r.Data;
        if (d.Lines.Count == 0)
        {
            yield return StoreErrors.ExpenseEmpty;
        }

        if (d.Lines.Count > 80)
        {
            yield return Error.Validation("lines", "Máximo 80 productos por compra.");
        }

        if (!Enum.IsDefined(d.Kind) || !Enum.IsDefined(d.PaidWith))
        {
            yield return Error.Validation("kind", "Tipo o método de pago inválido.");
        }

        foreach (var e in StoreRules.Date(d.Date)) { yield return e; }
        foreach (var e in StoreRules.Text(d.Supplier, "supplier", 120)) { yield return e; }
        foreach (var e in StoreRules.Text(d.Invoice, "invoice", 60)) { yield return e; }
        foreach (var e in StoreRules.Text(d.Note, "note", 200)) { yield return e; }

        foreach (var l in d.Lines)
        {
            foreach (var e in StoreRules.Text(l.Description, "description", 120, required: true)) { yield return e; }
            foreach (var e in StoreRules.Quantity(l.Quantity, "quantity")) { yield return e; }
            foreach (var e in StoreRules.Money(l.UnitPrice, "unitPrice", allowZero: true)) { yield return e; }
        }
    }
}

internal sealed class CreateExpenseHandler(IStoreRepository store, ISupplyRepository supplies, IClock clock, IBusinessSettings business, IUnitOfWork uow)
    : IRequestHandler<CreateExpenseCommand, ExpenseDto>
{
    public async Task<Result<ExpenseDto>> Handle(CreateExpenseCommand request, CancellationToken cancellationToken)
    {
        var d = request.Data;
        var ids = d.Lines.Where(l => l.SupplyId is not null).Select(l => l.SupplyId!.Value).Distinct().ToList();
        var byId = (await supplies.GetByIdsAsync(ids, cancellationToken)).ToDictionary(s => s.Id);
        if (byId.Count != ids.Count)
        {
            return StoreErrors.SupplyNotFound;
        }

        var expense = new Expense(StoreTime.At(d.Date, clock.UtcNow, business.TimeZone), d.Supplier, d.Invoice, d.Kind, d.PaidWith, d.Note);
        foreach (var line in d.Lines)
        {
            expense.AddLine(line.Description, line.SupplyId, line.Quantity, line.UnitPrice);
            if (line.SupplyId is { } sid)
            {
                byId[sid].AddPurchase(line.Quantity, line.UnitPrice); // cantidad = paquetes comprados
            }
        }

        store.AddExpense(expense);
        await uow.SaveChangesAsync(cancellationToken);
        return expense.ToDto();
    }
}

public sealed record GetExpensesQuery(DateOnly? From, DateOnly? To) : IQuery<IReadOnlyList<ExpenseDto>>;

internal sealed class GetExpensesHandler(IStoreRepository store, IClock clock, IBusinessSettings business)
    : IRequestHandler<GetExpensesQuery, IReadOnlyList<ExpenseDto>>
{
    public async Task<Result<IReadOnlyList<ExpenseDto>>> Handle(GetExpensesQuery request, CancellationToken cancellationToken)
    {
        var tz = business.TimeZone;
        var today = StoreTime.Today(clock.UtcNow, tz);
        var to = request.To ?? today;
        var from = request.From ?? StoreTime.MonthStart(to);
        if (from > to || to.DayNumber - from.DayNumber > 400)
        {
            return StoreErrors.InvalidDate;
        }

        var (a, b) = StoreTime.Range(from, to, tz);
        var list = await store.GetExpensesAsync(a, b, cancellationToken);
        return list.OrderByDescending(e => e.At).Select(e => e.ToDto()).ToList();
    }
}

/// <summary>Corrige una compra: deshace lo que sumó al inventario y la registra de nuevo con los datos correctos.</summary>
public sealed record UpdateExpenseCommand(Guid Id, CreateExpenseRequest Data) : ICommand<ExpenseDto>;

internal sealed class UpdateExpenseValidator : IValidator<UpdateExpenseCommand>
{
    public IEnumerable<Error> Validate(UpdateExpenseCommand r) => new CreateExpenseValidator().Validate(new CreateExpenseCommand(r.Data));
}

internal sealed class UpdateExpenseHandler(IStoreRepository store, ISupplyRepository supplies, IClock clock, IBusinessSettings business, IUnitOfWork uow)
    : IRequestHandler<UpdateExpenseCommand, ExpenseDto>
{
    public async Task<Result<ExpenseDto>> Handle(UpdateExpenseCommand request, CancellationToken cancellationToken)
    {
        var old = await store.GetExpenseAsync(request.Id, cancellationToken);
        if (old is null)
        {
            return StoreErrors.ExpenseNotFound;
        }

        var d = request.Data;
        var ids = old.Lines.Where(l => l.SupplyId is not null).Select(l => l.SupplyId!.Value)
            .Concat(d.Lines.Where(l => l.SupplyId is not null).Select(l => l.SupplyId!.Value)).Distinct().ToList();
        var byId = (await supplies.GetByIdsAsync(ids, cancellationToken)).ToDictionary(s => s.Id);
        if (d.Lines.Any(l => l.SupplyId is { } sid && !byId.ContainsKey(sid)))
        {
            return StoreErrors.SupplyNotFound;
        }

        foreach (var line in old.Lines.Where(l => l.SupplyId is not null && byId.ContainsKey(l.SupplyId.Value)))
        {
            var supply = byId[line.SupplyId!.Value];
            supply.Consume(line.Quantity * supply.PackSize);
        }

        // Si no cambió la fecha, conserva la hora original.
        var at = d.Date is null || d.Date == StoreTime.LocalDate(old.At, business.TimeZone) ? old.At : StoreTime.At(d.Date, clock.UtcNow, business.TimeZone);
        var expense = new Expense(at, d.Supplier, d.Invoice, d.Kind, d.PaidWith, d.Note);
        foreach (var line in d.Lines)
        {
            expense.AddLine(line.Description, line.SupplyId, line.Quantity, line.UnitPrice);
            if (line.SupplyId is { } sid)
            {
                byId[sid].AddPurchase(line.Quantity, line.UnitPrice);
            }
        }

        store.RemoveExpense(old);
        store.AddExpense(expense);
        await uow.SaveChangesAsync(cancellationToken);
        return expense.ToDto();
    }
}

/// <summary>Borra una compra mal registrada y devuelve el inventario que había sumado.</summary>
public sealed record DeleteExpenseCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteExpenseHandler(IStoreRepository store, ISupplyRepository supplies, IUnitOfWork uow) : IRequestHandler<DeleteExpenseCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteExpenseCommand request, CancellationToken cancellationToken)
    {
        var expense = await store.GetExpenseAsync(request.Id, cancellationToken);
        if (expense is null)
        {
            return StoreErrors.ExpenseNotFound;
        }

        var ids = expense.Lines.Where(l => l.SupplyId is not null).Select(l => l.SupplyId!.Value).Distinct().ToList();
        var byId = (await supplies.GetByIdsAsync(ids, cancellationToken)).ToDictionary(s => s.Id);
        foreach (var line in expense.Lines.Where(l => l.SupplyId is not null))
        {
            if (byId.TryGetValue(line.SupplyId!.Value, out var supply))
            {
                supply.Consume(line.Quantity * supply.PackSize);
            }
        }

        store.RemoveExpense(expense);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

// =====================================================================
//  Fiados (por cobrar)
// =====================================================================

public sealed record CreditEntryDto(Guid Id, CreditKind Kind, decimal Amount, DateTimeOffset At, string? MethodLabel, string? Note, bool FromSale);

public sealed record CreditCustomerDto(string Customer, decimal Balance, decimal Charged, decimal Paid, int? DaysUnpaid, DateTimeOffset LastMovement,
    IReadOnlyList<CreditEntryDto> Entries);

public sealed record CreditsDto(decimal TotalOwed, int CustomersOwing, IReadOnlyList<CreditCustomerDto> Customers);

public sealed record GetCreditsQuery : IQuery<CreditsDto>;

internal sealed class GetCreditsHandler(IStoreRepository store, IClock clock, IBusinessSettings business) : IRequestHandler<GetCreditsQuery, CreditsDto>
{
    public async Task<Result<CreditsDto>> Handle(GetCreditsQuery request, CancellationToken cancellationToken)
    {
        var tz = business.TimeZone;
        var today = StoreTime.Today(clock.UtcNow, tz);
        var entries = await store.GetCreditsAsync(cancellationToken);
        var customers = entries
            .GroupBy(e => e.Customer.Trim().ToUpperInvariant())
            .Select(g =>
            {
                var charged = g.Where(e => e.Kind == CreditKind.Cargo).Sum(e => e.Amount);
                var paid = g.Where(e => e.Kind == CreditKind.Abono).Sum(e => e.Amount);
                var name = g.OrderByDescending(e => e.At).First().Customer;
                return new CreditCustomerDto(name, charged - paid, charged, paid, StoreMath.OldestUnpaidDays(g, today, tz), g.Max(e => e.At),
                    g.OrderByDescending(e => e.At)
                        .Select(e => new CreditEntryDto(e.Id, e.Kind, e.Amount, e.At, e.Method is { } m ? StoreMath.PaymentLabel(m) : null, e.Note, e.SaleId is not null))
                        .ToList());
            })
            .OrderByDescending(c => c.Balance > 0).ThenByDescending(c => c.DaysUnpaid ?? -1).ThenBy(c => c.Customer)
            .ToList();
        var owing = customers.Where(c => c.Balance > 0).ToList();
        return new CreditsDto(owing.Sum(c => c.Balance), owing.Count, customers);
    }
}

public sealed record AddCreditCommand(string Customer, CreditKind Kind, decimal Amount, StorePayment? Method, string? Note, DateOnly? Date = null) : ICommand<Unit>;

internal sealed class AddCreditValidator : IValidator<AddCreditCommand>
{
    public IEnumerable<Error> Validate(AddCreditCommand r)
    {
        foreach (var e in StoreRules.Text(r.Customer, "customer", 80, required: true)) { yield return e; }
        foreach (var e in StoreRules.Money(r.Amount, "amount")) { yield return e; }
        foreach (var e in StoreRules.Text(r.Note, "note", 200)) { yield return e; }
        foreach (var e in StoreRules.Date(r.Date)) { yield return e; }
        if (r.Kind == CreditKind.Abono && (r.Method is null or StorePayment.Fiado || !Enum.IsDefined(r.Method.Value)))
        {
            yield return Error.Validation("method", "Indica con qué pagó (efectivo, Nequi…).");
        }
    }
}

internal sealed class AddCreditHandler(IStoreRepository store, IClock clock, IBusinessSettings business, IUnitOfWork uow) : IRequestHandler<AddCreditCommand, Unit>
{
    public async Task<Result<Unit>> Handle(AddCreditCommand request, CancellationToken cancellationToken)
    {
        var at = StoreTime.At(request.Date, clock.UtcNow, business.TimeZone);
        store.AddCredit(new CreditEntry(request.Customer, request.Kind, request.Amount, at,
            request.Kind == CreditKind.Abono ? request.Method : null, request.Note, null));
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record DeleteCreditCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteCreditHandler(IStoreRepository store, IUnitOfWork uow) : IRequestHandler<DeleteCreditCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteCreditCommand request, CancellationToken cancellationToken)
    {
        var entry = await store.GetCreditAsync(request.Id, cancellationToken);
        if (entry is null)
        {
            return StoreErrors.CreditNotFound;
        }

        if (entry.SaleId is not null)
        {
            return StoreErrors.CreditFromSale;
        }

        store.RemoveCredit(entry);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

// =====================================================================
//  Flujo de plata por cuenta (base del cierre y de los saldos)
// =====================================================================

public sealed record AccountFlow(decimal Sales, decimal CreditPayments, decimal Expenses, decimal OwnIn, decimal OwnOut)
{
    public decimal Net => Sales + CreditPayments - Expenses + OwnIn - OwnOut;
}

internal static class MoneyFlow
{
    public static AccountFlow For(StoreAccount account, IEnumerable<Sale> sales, IEnumerable<CreditEntry> credits,
        IEnumerable<Expense> expenses, IEnumerable<OwnMovement> own) => new(
        sales.Where(s => !s.IsVoided && StoreMoney.AccountFor(s.Payment) == account).Sum(s => s.Total),
        credits.Where(c => c.Kind == CreditKind.Abono && c.Method is { } m && StoreMoney.AccountFor(m) == account).Sum(c => c.Amount),
        expenses.Where(e => StoreMoney.AccountFor(e.PaidWith) == account).Sum(e => e.Total),
        own.Where(m => m.To == account).Sum(m => m.Amount),
        own.Where(m => m.From == account).Sum(m => m.Amount));
}

// =====================================================================
//  Cierre de caja
// =====================================================================

public sealed record ClosingDto(
    DateOnly Date,
    bool Saved,
    decimal OpeningBase,
    decimal CashSales,
    decimal CashCreditPayments,
    decimal CashExpenses,
    decimal CashOwnIn,
    decimal CashOwnOut,
    decimal ExpectedCash,
    decimal? CountedCash,
    decimal? Difference,
    string State,
    string? Note,
    decimal TotalSales,
    IReadOnlyList<PaymentTotalDto> SalesByPayment);

public sealed record GetClosingQuery(DateOnly? Date) : IQuery<ClosingDto>;

internal sealed class ClosingCalculator(IStoreRepository store, IBusinessSettings business)
{
    public async Task<ClosingDto> BuildAsync(DateOnly date, CashClosing? saved, CancellationToken ct)
    {
        var tz = business.TimeZone;
        var (from, to) = StoreTime.Range(date, date, tz);
        var sales = await store.GetSalesAsync(from, to, ct);
        var expenses = await store.GetExpensesAsync(from, to, ct);
        var own = await store.GetOwnMovementsAsync(from, to, ct);
        var credits = (await store.GetCreditsAsync(ct)).Where(c => c.At >= from && c.At < to).ToList();
        var flow = MoneyFlow.For(StoreAccount.Efectivo, sales, credits, expenses, own);

        var openingBase = saved?.OpeningBase ?? await DefaultBaseAsync(date, ct);
        var expected = openingBase + flow.Net;
        decimal? diff = saved?.CountedCash is { } counted ? counted - expected : null;
        var valid = sales.Where(s => !s.IsVoided).ToList();
        var byPayment = valid.GroupBy(s => s.Payment)
            .Select(g => new PaymentTotalDto(g.Key, StoreMath.PaymentLabel(g.Key), g.Sum(s => s.Total), g.Count()))
            .OrderByDescending(p => p.Total).ToList();

        return new ClosingDto(date, saved is not null, openingBase, flow.Sales, flow.CreditPayments, flow.Expenses, flow.OwnIn, flow.OwnOut,
            expected, saved?.CountedCash, diff, StoreMath.ClosingState(diff), saved?.Note, valid.Sum(s => s.Total), byPayment);
    }

    /// <summary>La base de hoy es, por defecto, lo que se contó en el último cierre.</summary>
    private async Task<decimal> DefaultBaseAsync(DateOnly date, CancellationToken ct)
    {
        var previous = await store.GetClosingsAsync(date.AddDays(-31), date.AddDays(-1), ct);
        return previous.OrderByDescending(c => c.Date).FirstOrDefault(c => c.CountedCash is not null)?.CountedCash ?? 0;
    }
}

internal sealed class GetClosingHandler(IStoreRepository store, ClosingCalculator calculator, IClock clock, IBusinessSettings business)
    : IRequestHandler<GetClosingQuery, ClosingDto>
{
    public async Task<Result<ClosingDto>> Handle(GetClosingQuery request, CancellationToken cancellationToken)
    {
        var date = request.Date ?? StoreTime.Today(clock.UtcNow, business.TimeZone);
        return await calculator.BuildAsync(date, await store.GetClosingAsync(date, cancellationToken), cancellationToken);
    }
}

public sealed record SaveClosingCommand(DateOnly Date, decimal OpeningBase, decimal? CountedCash, string? Note) : ICommand<ClosingDto>;

internal sealed class SaveClosingValidator : IValidator<SaveClosingCommand>
{
    public IEnumerable<Error> Validate(SaveClosingCommand r)
    {
        foreach (var e in StoreRules.Date(r.Date)) { yield return e; }
        foreach (var e in StoreRules.Money(r.OpeningBase, "openingBase", allowZero: true)) { yield return e; }
        foreach (var e in StoreRules.Money(r.CountedCash ?? 0, "countedCash", allowZero: true)) { yield return e; }
        foreach (var e in StoreRules.Text(r.Note, "note", 200)) { yield return e; }
    }
}

internal sealed class SaveClosingHandler(IStoreRepository store, ClosingCalculator calculator, IUnitOfWork uow)
    : IRequestHandler<SaveClosingCommand, ClosingDto>
{
    public async Task<Result<ClosingDto>> Handle(SaveClosingCommand request, CancellationToken cancellationToken)
    {
        var closing = await store.GetClosingAsync(request.Date, cancellationToken);
        if (closing is null)
        {
            closing = new CashClosing(request.Date, request.OpeningBase, request.CountedCash, request.Note);
            store.AddClosing(closing);
        }
        else
        {
            closing.Update(request.OpeningBase, request.CountedCash, request.Note);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return await calculator.BuildAsync(request.Date, closing, cancellationToken);
    }
}

public sealed record GetClosingHistoryQuery(int Days = 45) : IQuery<IReadOnlyList<ClosingDto>>;

internal sealed class GetClosingHistoryHandler(IStoreRepository store, ClosingCalculator calculator, IClock clock, IBusinessSettings business)
    : IRequestHandler<GetClosingHistoryQuery, IReadOnlyList<ClosingDto>>
{
    public async Task<Result<IReadOnlyList<ClosingDto>>> Handle(GetClosingHistoryQuery request, CancellationToken cancellationToken)
    {
        var today = StoreTime.Today(clock.UtcNow, business.TimeZone);
        var list = await store.GetClosingsAsync(today.AddDays(-Math.Clamp(request.Days, 1, 120)), today, cancellationToken);
        var result = new List<ClosingDto>();
        foreach (var c in list.OrderByDescending(c => c.Date))
        {
            result.Add(await calculator.BuildAsync(c.Date, c, cancellationToken));
        }

        return result;
    }
}

// =====================================================================
//  Saldos de cuentas y movimientos propios
// =====================================================================

public sealed record AccountBalanceDto(StoreAccount Account, string Label, decimal StartBalance, decimal Sales, decimal CreditPayments,
    decimal Expenses, decimal OwnIn, decimal OwnOut, decimal Yield, decimal Expected);

public sealed record OwnMovementDto(Guid Id, DateTimeOffset At, OwnMovementKind Kind, string? From, string? To, decimal Amount, string? Note);

public sealed record BalancesDto(DateTimeOffset? CountedAt, decimal Total, IReadOnlyList<AccountBalanceDto> Accounts, IReadOnlyList<OwnMovementDto> Movements);

public sealed record GetBalancesQuery : IQuery<BalancesDto>;

internal sealed class GetBalancesHandler(IStoreRepository store, IClock clock) : IRequestHandler<GetBalancesQuery, BalancesDto>
{
    public async Task<Result<BalancesDto>> Handle(GetBalancesQuery request, CancellationToken cancellationToken)
    {
        var settings = await store.GetSettingsAsync(cancellationToken);
        var now = clock.UtcNow;
        var from = settings.BalancesCountedAt ?? DateTimeOffset.UnixEpoch;
        var sales = await store.GetSalesAsync(from, now.AddMinutes(1), cancellationToken);
        var expenses = await store.GetExpensesAsync(from, now.AddMinutes(1), cancellationToken);
        var own = await store.GetOwnMovementsAsync(from, now.AddMinutes(1), cancellationToken);
        var credits = (await store.GetCreditsAsync(cancellationToken)).Where(c => c.At >= from).ToList();
        var days = settings.BalancesCountedAt is { } at ? (int)(now - at).TotalDays : 0;

        var accounts = Enum.GetValues<StoreAccount>()
            .Select(a =>
            {
                var flow = MoneyFlow.For(a, sales, credits, expenses, own);
                var start = a switch
                {
                    StoreAccount.Efectivo => settings.CashStartBalance,
                    StoreAccount.CajitaNu => settings.NuStartBalance,
                    _ => 0,
                };
                var yield = a == StoreAccount.CajitaNu ? StoreMath.NuYield(start, settings.NuAnnualYieldPercent, days) : 0;
                return new AccountBalanceDto(a, StoreMath.AccountLabel(a), start, flow.Sales, flow.CreditPayments, flow.Expenses, flow.OwnIn,
                    flow.OwnOut, yield, start + flow.Net + yield);
            })
            .Where(a => a.Account is StoreAccount.Efectivo or StoreAccount.CajitaNu || a.Expected != 0)
            .ToList();

        var movements = (await store.GetOwnMovementsAsync(now.AddDays(-120), now.AddMinutes(1), cancellationToken))
            .OrderByDescending(m => m.At)
            .Select(m => new OwnMovementDto(m.Id, m.At, m.Kind, m.From is { } f ? StoreMath.AccountLabel(f) : null,
                m.To is { } t ? StoreMath.AccountLabel(t) : null, m.Amount, m.Note))
            .ToList();
        return new BalancesDto(settings.BalancesCountedAt, accounts.Sum(a => a.Expected), accounts, movements);
    }
}

/// <summary>Punto de partida: lo que hay de verdad en cada cuenta en este momento.</summary>
public sealed record SetBalancesCommand(decimal Cash, decimal Nu) : ICommand<Unit>;

internal sealed class SetBalancesValidator : IValidator<SetBalancesCommand>
{
    public IEnumerable<Error> Validate(SetBalancesCommand r) =>
        StoreRules.Money(r.Cash, "cash", allowZero: true).Concat(StoreRules.Money(r.Nu, "nu", allowZero: true));
}

internal sealed class SetBalancesHandler(IStoreRepository store, IClock clock, IUnitOfWork uow) : IRequestHandler<SetBalancesCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SetBalancesCommand request, CancellationToken cancellationToken)
    {
        var settings = await store.GetSettingsAsync(cancellationToken);
        settings.SetBalances(clock.UtcNow, request.Cash, request.Nu);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record AddOwnMovementCommand(OwnMovementKind Kind, StoreAccount? From, StoreAccount? To, decimal Amount, string? Note, DateOnly? Date = null)
    : ICommand<Unit>;

internal sealed class AddOwnMovementValidator : IValidator<AddOwnMovementCommand>
{
    public IEnumerable<Error> Validate(AddOwnMovementCommand r)
    {
        foreach (var e in StoreRules.Money(r.Amount, "amount")) { yield return e; }
        foreach (var e in StoreRules.Text(r.Note, "note", 200)) { yield return e; }
        foreach (var e in StoreRules.Date(r.Date)) { yield return e; }
        if (r.From is null && r.To is null)
        {
            yield return Error.Validation("from", "Indica de qué cuenta sale o a cuál entra.");
        }

        if (r.From is not null && r.From == r.To)
        {
            yield return Error.Validation("to", "La cuenta de origen y destino no pueden ser la misma.");
        }

        if (!Enum.IsDefined(r.Kind) || (r.From is { } f && !Enum.IsDefined(f)) || (r.To is { } t && !Enum.IsDefined(t)))
        {
            yield return Error.Validation("kind", "Tipo o cuenta inválidos.");
        }
    }
}

internal sealed class AddOwnMovementHandler(IStoreRepository store, IClock clock, IBusinessSettings business, IUnitOfWork uow)
    : IRequestHandler<AddOwnMovementCommand, Unit>
{
    public async Task<Result<Unit>> Handle(AddOwnMovementCommand request, CancellationToken cancellationToken)
    {
        store.AddOwnMovement(new OwnMovement(StoreTime.At(request.Date, clock.UtcNow, business.TimeZone), request.Kind, request.From, request.To,
            request.Amount, request.Note));
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

public sealed record DeleteOwnMovementCommand(Guid Id) : ICommand<Unit>;

internal sealed class DeleteOwnMovementHandler(IStoreRepository store, IUnitOfWork uow) : IRequestHandler<DeleteOwnMovementCommand, Unit>
{
    public async Task<Result<Unit>> Handle(DeleteOwnMovementCommand request, CancellationToken cancellationToken)
    {
        var movement = await store.GetOwnMovementAsync(request.Id, cancellationToken);
        if (movement is null)
        {
            return StoreErrors.MovementNotFound;
        }

        store.RemoveOwnMovement(movement);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
