using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Enums;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Orders;

// Seguimiento público por código secreto (clientes invitados y registrados) y conciliación de pagos.

internal static class TrackingRules
{
    public static bool IsValidCode(string? code) =>
        !string.IsNullOrWhiteSpace(code) && code.Length is >= 16 and <= 32 && code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}

public sealed record TrackOrderQuery(string Code) : IQuery<OrderDto>;

internal sealed class TrackOrderHandler(IOrderRepository orders) : IRequestHandler<TrackOrderQuery, OrderDto>
{
    public async Task<Result<OrderDto>> Handle(TrackOrderQuery request, CancellationToken cancellationToken)
    {
        if (!TrackingRules.IsValidCode(request.Code) ||
            await orders.GetByTrackingCodeAsync(request.Code, cancellationToken) is not { } order)
        {
            return DomainErrors.Order.NotFound;
        }

        // Vista pública: sin teléfono (minimización de datos).
        return order.ToDto(includeContact: false);
    }
}

/// <summary>Genera (de nuevo) el enlace de pago de Mercado Pago para un pedido pendiente.</summary>
public sealed record StartPaymentCommand(string Code) : ICommand<CheckoutSession>;

internal sealed class StartPaymentHandler(IOrderRepository orders, IPaymentGateway gateway, IPaymentSettings settings)
    : IRequestHandler<StartPaymentCommand, CheckoutSession>
{
    public async Task<Result<CheckoutSession>> Handle(StartPaymentCommand request, CancellationToken cancellationToken)
    {
        if (!settings.OnlineEnabled)
        {
            return DomainErrors.Payment.Disabled;
        }

        if (!TrackingRules.IsValidCode(request.Code) ||
            await orders.GetByTrackingCodeAsync(request.Code, cancellationToken) is not { } order)
        {
            return DomainErrors.Order.NotFound;
        }

        if (order.PaymentMethod != PaymentMethod.Online)
        {
            return DomainErrors.Order.NotOnlinePayment;
        }

        if (order.PaymentStatus == PaymentStatus.Approved)
        {
            return DomainErrors.Order.AlreadyPaid;
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return DomainErrors.Order.CannotCancel;
        }

        try
        {
            return await gateway.CreateCheckoutAsync(order, order.GuestEmail ?? order.User?.Email, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return DomainErrors.Payment.GatewayError;
        }
    }
}

/// <summary>
/// Aplica al pedido el estado real de un pago consultado DIRECTAMENTE a la pasarela.
/// Nunca se confía en parámetros que llegan del navegador.
/// </summary>
internal sealed class PaymentReconciler(IOrderRepository orders, IClock clock, IUnitOfWork uow)
{
    public async Task<Order?> ApplyAsync(GatewayPayment payment, CancellationToken ct)
    {
        if (payment.OrderId is not { } orderId || await orders.GetByIdAsync(orderId, ct) is not { } order)
        {
            return null;
        }

        // Un pago en otra moneda nunca se acepta como pago del pedido (anti "falsear un pago").
        if (!string.Equals(payment.Currency, "COP", StringComparison.OrdinalIgnoreCase))
        {
            return order;
        }

        switch (payment.Status)
        {
            case GatewayPaymentStatus.Approved:
                order.MarkPaid(payment.Id, payment.Amount, clock.UtcNow);
                break;
            case GatewayPaymentStatus.Rejected:
                order.MarkPaymentRejected(payment.Id);
                break;
            case GatewayPaymentStatus.Refunded:
                order.MarkPaymentRefunded(payment.Id);
                break;
        }

        await uow.SaveChangesAsync(ct);
        return order;
    }
}

/// <summary>Notificación (webhook) de Mercado Pago ya validada por firma.</summary>
public sealed record ProcessPaymentNotificationCommand(string PaymentId) : ICommand<Unit>;

internal sealed class ProcessPaymentNotificationHandler(IPaymentGateway gateway, PaymentReconciler reconciler)
    : IRequestHandler<ProcessPaymentNotificationCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ProcessPaymentNotificationCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.PaymentId) || request.PaymentId.Length > 40 || !request.PaymentId.All(char.IsAsciiDigit))
        {
            return Unit.Value;
        }

        var payment = await gateway.GetPaymentAsync(request.PaymentId, cancellationToken);
        if (payment is not null)
        {
            await reconciler.ApplyAsync(payment, cancellationToken);
        }

        return Unit.Value;
    }
}

/// <summary>Al volver de Mercado Pago, la web pide verificar el pago (respaldo si el webhook tarda).</summary>
public sealed record SyncPaymentCommand(string Code) : ICommand<OrderDto>;

internal sealed class SyncPaymentHandler(IOrderRepository orders, IPaymentGateway gateway, PaymentReconciler reconciler)
    : IRequestHandler<SyncPaymentCommand, OrderDto>
{
    public async Task<Result<OrderDto>> Handle(SyncPaymentCommand request, CancellationToken cancellationToken)
    {
        if (!TrackingRules.IsValidCode(request.Code) ||
            await orders.GetByTrackingCodeAsync(request.Code, cancellationToken) is not { } order)
        {
            return DomainErrors.Order.NotFound;
        }

        if (order.PaymentMethod == PaymentMethod.Online && order.PaymentStatus != PaymentStatus.Approved)
        {
            try
            {
                if (await gateway.FindLatestPaymentAsync(order.Id, cancellationToken) is { } payment)
                {
                    order = await reconciler.ApplyAsync(payment, cancellationToken) ?? order;
                }
            }
            catch (HttpRequestException)
            {
                // Si la pasarela no responde, se devuelve el estado actual; el webhook lo actualizará.
            }
        }

        return order.ToDto(includeContact: false);
    }
}

// ---------- Configuración pública del pago (para mostrar la comisión ANTES de pagar) ----------

public sealed record PaymentOptionsDto(bool OnlineEnabled, decimal FeePercent, decimal FeeFixed, decimal FeeVatPercent, bool PassFeeToCustomer);

public sealed record GetPaymentOptionsQuery : IQuery<PaymentOptionsDto>;

internal sealed class GetPaymentOptionsHandler(IPaymentSettings s) : IRequestHandler<GetPaymentOptionsQuery, PaymentOptionsDto>
{
    public Task<Result<PaymentOptionsDto>> Handle(GetPaymentOptionsQuery request, CancellationToken cancellationToken) =>
        Task.FromResult<Result<PaymentOptionsDto>>(
            new PaymentOptionsDto(s.OnlineEnabled, s.FeePercent, s.FeeFixed, s.FeeVatPercent, s.PassFeeToCustomer));
}

// ---------- Cotización exacta de la comisión para el carrito ----------

public sealed record QuoteRequest(IReadOnlyList<CreateOrderItem> Items, DeliveryType DeliveryType);

public sealed record QuoteDto(decimal Subtotal, decimal DeliveryFee, decimal PaymentFee, decimal TotalOnline, decimal TotalOnDelivery);

public sealed record QuoteOrderQuery(QuoteRequest Data) : IQuery<QuoteDto>;

internal sealed class QuoteOrderValidator : IValidator<QuoteOrderQuery>
{
    public IEnumerable<Error> Validate(QuoteOrderQuery r)
    {
        if (r.Data.Items is null || r.Data.Items.Count is 0 or > 40 || r.Data.Items.Any(i => i.Quantity is < 1 or > Order.MaxQuantityPerItem))
        {
            yield return DomainErrors.Order.InvalidQuantity;
        }
    }
}

internal sealed class QuoteOrderHandler(IProductRepository products, IBusinessSettings business, IPaymentSettings payments)
    : IRequestHandler<QuoteOrderQuery, QuoteDto>
{
    public async Task<Result<QuoteDto>> Handle(QuoteOrderQuery request, CancellationToken cancellationToken)
    {
        var ids = request.Data.Items.Select(i => i.ProductId).Distinct().ToList();
        var catalog = (await products.GetByIdsAsync(ids, cancellationToken)).ToDictionary(p => p.Id);
        var subtotal = request.Data.Items.Where(i => catalog.ContainsKey(i.ProductId)).Sum(i => catalog[i.ProductId].Price * i.Quantity);
        var delivery = request.Data.DeliveryType == DeliveryType.Delivery ? business.DeliveryFee : 0;
        var fee = payments.OnlineEnabled ? PaymentFeeCalculator.Calculate(subtotal + delivery, payments) : 0;
        return new QuoteDto(subtotal, delivery, fee, subtotal + delivery + fee, subtotal + delivery);
    }
}

// ---------- Zona de domicilios (para que la web avise ANTES de pedir) ----------

public sealed record DeliveryZoneDto(string City, double CenterLatitude, double CenterLongitude, double RadiusKm, decimal DeliveryFee);

public sealed record GetDeliveryZoneQuery : IQuery<DeliveryZoneDto>;

internal sealed class GetDeliveryZoneHandler(IDeliveryZone zone, IBusinessSettings business)
    : IRequestHandler<GetDeliveryZoneQuery, DeliveryZoneDto>
{
    public Task<Result<DeliveryZoneDto>> Handle(GetDeliveryZoneQuery request, CancellationToken cancellationToken) =>
        Task.FromResult<Result<DeliveryZoneDto>>(
            new DeliveryZoneDto(zone.City, zone.CenterLatitude, zone.CenterLongitude, zone.RadiusKm, business.DeliveryFee));
}
