using Taffy.Application.Abstractions.Services;

namespace Taffy.Application.Features.Orders;

/// <summary>
/// Calcula la comisión de la pasarela para trasladarla al cliente de forma que el negocio
/// reciba el valor completo del pedido ("gross-up"):
///   total = (base + fijo·(1+IVA)) / (1 − %·(1+IVA))
/// Se redondea hacia arriba a la centena para manejar valores fáciles.
/// </summary>
public static class PaymentFeeCalculator
{
    public static decimal Calculate(decimal amount, IPaymentSettings s)
    {
        if (!s.PassFeeToCustomer || amount <= 0)
        {
            return 0;
        }

        var vat = 1 + (s.FeeVatPercent / 100m);
        var rate = s.FeePercent / 100m * vat;
        if (rate >= 1)
        {
            throw new InvalidOperationException("Porcentaje de comisión inválido.");
        }

        var gross = (amount + (s.FeeFixed * vat)) / (1 - rate);
        var fee = gross - amount;
        return Math.Ceiling(fee / 100m) * 100m;
    }
}
