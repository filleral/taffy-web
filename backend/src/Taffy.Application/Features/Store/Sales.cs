using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Enums;

namespace Taffy.Application.Features.Store;

// Hoja "Registro": ventas del local (caja rápida) y de la web (al entregar el pedido).

public sealed record SaleLineRequest(Guid? ProductId, int Quantity, decimal? UnitPrice, string? Name = null);

public sealed record SaleLineDto(Guid? ProductId, string Product, string Category, int Quantity, decimal Amount, decimal ListPrice, decimal Cost);

public sealed record SaleDto(
    Guid Id,
    DateTimeOffset At,
    string Channel,
    StorePayment Payment,
    string PaymentLabel,
    string? Customer,
    decimal Total,
    decimal Cost,
    decimal Profit,
    bool IsVoided,
    IReadOnlyList<SaleLineDto> Lines);

public sealed record PaymentTotalDto(StorePayment Method, string Label, decimal Total, int Count);

public sealed record DaySalesDto(
    DateOnly Date,
    decimal Total,
    decimal Profit,
    int Count,
    decimal AverageTicket,
    IReadOnlyList<PaymentTotalDto> ByPayment,
    IReadOnlyList<SaleDto> Sales);

internal static class SaleMapping
{
    public static SaleDto ToDto(this Sale s) => new(
        s.Id, s.At, s.Channel.ToString(), s.Payment, StoreMath.PaymentLabel(s.Payment), s.CustomerNote, s.Total, Math.Round(s.Cost, 0),
        Math.Round(s.Total - s.Cost, 0), s.IsVoided,
        s.Lines.Select(l => new SaleLineDto(l.ProductId, l.ProductName, l.Category, l.Quantity, l.Amount, l.ListPrice, Math.Round(l.UnitCost * l.Quantity, 0))).ToList());

    public static StorePayment ToStorePayment(this PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => StorePayment.Efectivo,
        PaymentMethod.Nequi => StorePayment.Nequi,
        PaymentMethod.LlaveNu => StorePayment.LlaveNu,
        _ => StorePayment.MercadoPago,
    };
}

/// <summary>
/// Registra una venta: calcula el costo según receta, descuenta insumos y (si es del local) el inventario del plato,
/// y si es fiada crea la deuda del cliente. Lo usan la caja rápida y los pedidos web entregados.
/// </summary>
public sealed class SaleRecorder(IProductRepository products, ISupplyRepository supplies, IStoreRepository store)
{
    public async Task<Result<Sale>> RecordAsync(
        DateTimeOffset at, SaleChannel channel, StorePayment payment, string? customer, Guid? orderId,
        IReadOnlyList<SaleLineRequest> lines, bool touchProductStock, CancellationToken ct)
    {
        if (payment == StorePayment.Fiado && string.IsNullOrWhiteSpace(customer))
        {
            return StoreErrors.FiadoNeedsCustomer;
        }

        var ids = lines.Where(l => l.ProductId is not null).Select(l => l.ProductId!.Value).Distinct().ToList();
        var byId = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);
        var recipes = await supplies.GetRecipesAsync(ids, ct);
        var supplyById = (await supplies.GetByIdsAsync(recipes.Select(r => r.SupplyId).Distinct().ToList(), ct)).ToDictionary(s => s.Id);
        var recipeByProduct = recipes.GroupBy(r => r.ProductId).ToDictionary(g => g.Key, g => g.ToList());

        var sale = new Sale(at, channel, payment, customer, orderId);
        foreach (var line in lines)
        {
            if (line.ProductId is { } pid && byId.TryGetValue(pid, out var product))
            {
                var unitCost = StoreMath.RecipeCost(recipeByProduct.GetValueOrDefault(pid) ?? [], supplyById);
                var unitPrice = line.UnitPrice ?? product.Price;
                sale.AddLine(pid, product.Name, product.Category?.Name ?? "", line.Quantity, unitPrice * line.Quantity, product.Price, unitCost);
                if (touchProductStock && product.DecreaseStock(line.Quantity).IsFailure)
                {
                    product.SetStock(0); // se vendió en el local aunque el sistema dijera que no quedaba
                }
            }
            else
            {
                // Producto libre (no está en el menú) o eliminado.
                var name = string.IsNullOrWhiteSpace(line.Name) ? "Otro" : line.Name.Trim();
                var price = line.UnitPrice ?? 0;
                sale.AddLine(null, name, "Otros productos", line.Quantity, price * line.Quantity, price, 0);
            }
        }

        foreach (var (supplyId, qty) in Consumption.For(lines.Select(l => (l.ProductId, l.Quantity)), recipes))
        {
            supplyById[supplyId].Consume(qty);
        }

        store.AddSale(sale);
        if (payment == StorePayment.Fiado)
        {
            var detail = string.Join(", ", sale.Lines.Select(l => $"{l.Quantity} {l.ProductName}"));
            store.AddCredit(new CreditEntry(customer!, CreditKind.Cargo, sale.Total, at, null, detail.Length > 200 ? detail[..200] : detail, sale.Id));
        }

        return sale;
    }

    /// <summary>Pedido web entregado → venta. Idempotente: si ya existe, no hace nada.</summary>
    public async Task RecordOrderAsync(Order order, CancellationToken ct)
    {
        if (await store.SaleExistsForOrderAsync(order.Id, ct))
        {
            return;
        }

        var lines = order.Items.Select(i => new SaleLineRequest(i.ProductId, i.Quantity, i.UnitPrice)).ToList();
        if (order.DeliveryFee > 0)
        {
            lines.Add(new SaleLineRequest(null, 1, order.DeliveryFee, "Domicilio"));
        }

        var customer = order.User?.FullName ?? order.GuestName;
        await RecordAsync(order.CreatedAt == default ? DateTimeOffset.UtcNow : order.CreatedAt, SaleChannel.Web,
            order.PaymentMethod.ToStorePayment(), customer is null ? $"Pedido #{order.Number}" : $"#{order.Number} {customer}",
            order.Id, lines, touchProductStock: false, ct);
    }

    /// <summary>Anula: devuelve insumos e inventario, y borra el fiado que generó.</summary>
    public async Task VoidAsync(Sale sale, CancellationToken ct)
    {
        sale.Void();
        var ids = sale.Lines.Where(l => l.ProductId is not null).Select(l => l.ProductId!.Value).Distinct().ToList();
        var recipes = await supplies.GetRecipesAsync(ids, ct);
        var supplyById = (await supplies.GetByIdsAsync(recipes.Select(r => r.SupplyId).Distinct().ToList(), ct)).ToDictionary(s => s.Id);
        foreach (var (supplyId, qty) in Consumption.For(sale.Lines.Select(l => (l.ProductId, l.Quantity)), recipes))
        {
            supplyById[supplyId].Restore(qty);
        }

        if (sale.Channel == SaleChannel.Local)
        {
            var byId = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);
            foreach (var line in sale.Lines.Where(l => l.ProductId is not null))
            {
                if (byId.TryGetValue(line.ProductId!.Value, out var product))
                {
                    product.IncreaseStock(line.Quantity);
                }
            }
        }

        foreach (var credit in await store.GetCreditsBySaleAsync(sale.Id, ct))
        {
            store.RemoveCredit(credit);
        }
    }
}

public sealed record CreateSaleCommand(StorePayment Payment, string? Customer, IReadOnlyList<SaleLineRequest> Lines, DateOnly? Date = null) : ICommand<SaleDto>;

internal sealed class CreateSaleValidator : IValidator<CreateSaleCommand>
{
    public IEnumerable<Error> Validate(CreateSaleCommand r)
    {
        if (r.Lines.Count == 0)
        {
            yield return StoreErrors.SaleEmpty;
        }

        if (r.Lines.Count > 60)
        {
            yield return Error.Validation("lines", "Máximo 60 productos por venta.");
        }

        if (!Enum.IsDefined(r.Payment))
        {
            yield return Error.Validation("payment", "Método de pago inválido.");
        }

        foreach (var e in StoreRules.Text(r.Customer, "customer", 80)) { yield return e; }
        foreach (var e in StoreRules.Date(r.Date)) { yield return e; }

        foreach (var l in r.Lines)
        {
            if (l.Quantity is < 1 or > 500)
            {
                yield return Error.Validation("quantity", "La cantidad debe estar entre 1 y 500.");
            }

            if (l.UnitPrice is < 0 or > 10_000_000)
            {
                yield return Error.Validation("unitPrice", "El precio no es válido.");
            }

            if (l.ProductId is null && (string.IsNullOrWhiteSpace(l.Name) || l.UnitPrice is null or 0))
            {
                yield return Error.Validation("name", "Para un producto libre escribe el nombre y el precio.");
            }

            foreach (var e in StoreRules.Text(l.Name, "name", 120)) { yield return e; }
        }
    }
}

internal sealed class CreateSaleHandler(SaleRecorder recorder, IClock clock, IBusinessSettings business, IUnitOfWork uow)
    : IRequestHandler<CreateSaleCommand, SaleDto>
{
    public async Task<Result<SaleDto>> Handle(CreateSaleCommand request, CancellationToken cancellationToken)
    {
        var at = StoreTime.At(request.Date, clock.UtcNow, business.TimeZone);
        var result = await recorder.RecordAsync(at, SaleChannel.Local, request.Payment, request.Customer, null, request.Lines,
            touchProductStock: true, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return result.Value.ToDto();
    }
}

public sealed record GetDaySalesQuery(DateOnly? Date) : IQuery<DaySalesDto>;

internal sealed class GetDaySalesHandler(IStoreRepository store, IClock clock, IBusinessSettings business)
    : IRequestHandler<GetDaySalesQuery, DaySalesDto>
{
    public async Task<Result<DaySalesDto>> Handle(GetDaySalesQuery request, CancellationToken cancellationToken)
    {
        var tz = business.TimeZone;
        var date = request.Date ?? StoreTime.Today(clock.UtcNow, tz);
        var (from, to) = StoreTime.Range(date, date, tz);
        var sales = await store.GetSalesAsync(from, to, cancellationToken);
        var valid = sales.Where(s => !s.IsVoided).ToList();
        var total = valid.Sum(s => s.Total);
        var byPayment = valid.GroupBy(s => s.Payment)
            .Select(g => new PaymentTotalDto(g.Key, StoreMath.PaymentLabel(g.Key), g.Sum(s => s.Total), g.Count()))
            .OrderByDescending(p => p.Total).ToList();
        return new DaySalesDto(date, total, Math.Round(valid.Sum(s => s.Total - s.Cost), 0), valid.Count,
            valid.Count == 0 ? 0 : Math.Round(total / valid.Count, 0), byPayment,
            sales.OrderByDescending(s => s.At).Select(s => s.ToDto()).ToList());
    }
}

public sealed record VoidSaleCommand(Guid Id) : ICommand<Unit>;

internal sealed class VoidSaleHandler(IStoreRepository store, SaleRecorder recorder, IUnitOfWork uow) : IRequestHandler<VoidSaleCommand, Unit>
{
    public async Task<Result<Unit>> Handle(VoidSaleCommand request, CancellationToken cancellationToken)
    {
        var sale = await store.GetSaleAsync(request.Id, cancellationToken);
        if (sale is null)
        {
            return StoreErrors.SaleNotFound;
        }

        if (sale.IsVoided)
        {
            return StoreErrors.SaleAlreadyVoided;
        }

        await recorder.VoidAsync(sale, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
