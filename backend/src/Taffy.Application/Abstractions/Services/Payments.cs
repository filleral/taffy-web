using Taffy.Domain.Entities;

namespace Taffy.Application.Abstractions.Services;

/// <summary>Configuración del pago en línea y de la comisión trasladada al cliente.</summary>
public interface IPaymentSettings
{
    bool OnlineEnabled { get; }

    /// <summary>Porcentaje de la pasarela (ej. 3.29).</summary>
    decimal FeePercent { get; }

    /// <summary>Valor fijo por transacción en COP (ej. 800).</summary>
    decimal FeeFixed { get; }

    /// <summary>IVA sobre la comisión (ej. 19).</summary>
    decimal FeeVatPercent { get; }

    /// <summary>Si es false, el negocio asume la comisión y el cliente no la paga.</summary>
    bool PassFeeToCustomer { get; }
}

public sealed record CheckoutSession(string CheckoutUrl, string PreferenceId);

/// <summary>Estado de un pago según la pasarela (normalizado).</summary>
public sealed record GatewayPayment(string Id, GatewayPaymentStatus Status, decimal Amount, Guid? OrderId, string Currency = "COP");

public enum GatewayPaymentStatus
{
    Pending,
    Approved,
    Rejected,
    Refunded,
}

/// <summary>Puerto hacia la pasarela de pagos (Mercado Pago hoy; reemplazable sin tocar los casos de uso).</summary>
public interface IPaymentGateway
{
    Task<CheckoutSession> CreateCheckoutAsync(Order order, string? payerEmail, CancellationToken ct);
    Task<GatewayPayment?> GetPaymentAsync(string paymentId, CancellationToken ct);
    Task<GatewayPayment?> FindLatestPaymentAsync(Guid orderId, CancellationToken ct);
}

public interface ITrackingCodeGenerator
{
    string NewCode();
}
