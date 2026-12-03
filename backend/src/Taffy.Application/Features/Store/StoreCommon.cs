using Taffy.Domain.Common;
using Taffy.Domain.Entities;

namespace Taffy.Application.Features.Store;

public static class StoreErrors
{
    public static readonly Error SupplyNotFound = Error.NotFound("Store.SupplyNotFound", "El insumo no existe.");
    public static readonly Error SupplyNameInUse = Error.Conflict("Store.SupplyNameInUse", "Ya existe un insumo con ese nombre.");
    public static readonly Error SupplyInRecipes = Error.Conflict("Store.SupplyInRecipes", "El insumo está en recetas. Quítalo de las recetas primero.");
    public static readonly Error SaleNotFound = Error.NotFound("Store.SaleNotFound", "La venta no existe.");
    public static readonly Error SaleAlreadyVoided = Error.Conflict("Store.SaleAlreadyVoided", "La venta ya estaba anulada.");
    public static readonly Error SaleEmpty = Error.Validation("Store.SaleEmpty", "Agrega al menos un producto.");
    public static readonly Error FiadoNeedsCustomer = Error.Validation("Store.FiadoNeedsCustomer", "Para fiar escribe el nombre del cliente.");
    public static readonly Error ExpenseNotFound = Error.NotFound("Store.ExpenseNotFound", "La compra no existe.");
    public static readonly Error ExpenseEmpty = Error.Validation("Store.ExpenseEmpty", "Agrega al menos un producto a la compra.");
    public static readonly Error CreditNotFound = Error.NotFound("Store.CreditNotFound", "El movimiento no existe.");
    public static readonly Error CreditFromSale = Error.Conflict("Store.CreditFromSale", "Este fiado viene de una venta: anula la venta para quitarlo.");
    public static readonly Error MovementNotFound = Error.NotFound("Store.MovementNotFound", "El movimiento no existe.");
    public static readonly Error FixedCostNotFound = Error.NotFound("Store.FixedCostNotFound", "El gasto fijo no existe.");
    public static readonly Error ShoppingNotFound = Error.NotFound("Store.ShoppingNotFound", "El ítem no existe.");
    public static readonly Error ImageNotFound = Error.NotFound("Store.ImageNotFound", "La foto no existe.");
    public static readonly Error ImageInvalid = Error.Validation("Store.ImageInvalid", "La foto debe ser JPG, PNG o WEBP.");
    public static readonly Error ImageTooBig = Error.Validation("Store.ImageTooBig", "La foto pesa más de 2 MB.");
    public static readonly Error ImageLimit = Error.Conflict("Store.ImageLimit", $"Máximo {ProductImage.MaxPerProduct} fotos por plato.");
    public static readonly Error ImportNotEmpty = Error.Conflict("Store.ImportNotEmpty",
        "Ya hay ventas registradas. Marca «reemplazar» solo si estás seguro: la importación se suma a lo que ya existe.");
    public static readonly Error InvalidAmount = Error.Validation("amount", "El valor debe ser mayor que cero.");
    public static readonly Error InvalidDate = Error.Validation("date", "La fecha no es válida.");
}

/// <summary>Conversión entre el día del negocio (hora de Colombia) y UTC.</summary>
public static class StoreTime
{
    public static DateOnly Today(DateTimeOffset utcNow, TimeZoneInfo tz) => LocalDate(utcNow, tz);

    public static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo tz) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, tz).DateTime);

    /// <summary>Inicio del día local en UTC.</summary>
    public static DateTimeOffset StartUtc(DateOnly date, TimeZoneInfo tz)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, tz), TimeSpan.Zero);
    }

    /// <summary>Rango UTC [desde, hasta) que cubre los días locales from..to (incluidos).</summary>
    public static (DateTimeOffset From, DateTimeOffset To) Range(DateOnly from, DateOnly to, TimeZoneInfo tz) =>
        (StartUtc(from, tz), StartUtc(to.AddDays(1), tz));

    /// <summary>Instante UTC para una fecha local (si es hoy, la hora actual; si no, mediodía).</summary>
    public static DateTimeOffset At(DateOnly? date, DateTimeOffset utcNow, TimeZoneInfo tz)
    {
        if (date is null || date == Today(utcNow, tz))
        {
            return utcNow.ToUniversalTime();
        }

        var local = date.Value.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, tz), TimeSpan.Zero);
    }

    public static DateOnly MonthStart(DateOnly d) => new(d.Year, d.Month, 1);

    public static DateOnly MonthEnd(DateOnly d) => MonthStart(d).AddMonths(1).AddDays(-1);

    public static string DayName(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "Lunes",
        DayOfWeek.Tuesday => "Martes",
        DayOfWeek.Wednesday => "Miércoles",
        DayOfWeek.Thursday => "Jueves",
        DayOfWeek.Friday => "Viernes",
        DayOfWeek.Saturday => "Sábado",
        _ => "Domingo",
    };

    /// <summary>Días de venta (sin el día de descanso) entre dos fechas incluidas.</summary>
    public static int WorkDays(DateOnly from, DateOnly to, DayOfWeek restDay)
    {
        var n = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (d.DayOfWeek != restDay)
            {
                n++;
            }
        }

        return n;
    }
}

/// <summary>Cálculos del negocio, puros y probados (lo que antes hacían las fórmulas del Excel).</summary>
public static class StoreMath
{
    private static readonly HashSet<string> NonFoodIcons = ["drink", "snack", "candy"];

    public static bool IsFood(string? categoryIcon) => categoryIcon is null || !NonFoodIcons.Contains(categoryIcon);

    public static decimal TargetMargin(string? categoryIcon, StoreSettings s) =>
        IsFood(categoryIcon) ? s.FoodTargetMargin : s.OtherTargetMargin;

    /// <summary>Costo de un plato según su receta.</summary>
    public static decimal RecipeCost(IEnumerable<RecipeItem> items, IReadOnlyDictionary<Guid, Supply> supplies) =>
        Math.Round(items.Sum(i => supplies.TryGetValue(i.SupplyId, out var s) ? i.Quantity * s.UnitCost : 0), 0);

    /// <summary>Margen en % sobre el precio de venta.</summary>
    public static decimal Margin(decimal price, decimal cost) =>
        price <= 0 ? 0 : Math.Round((price - cost) / price * 100, 1);

    /// <summary>Precio para lograr el margen objetivo, redondeado hacia arriba a $100.</summary>
    public static decimal RecommendedPrice(decimal cost, decimal targetMarginPercent)
    {
        if (cost <= 0)
        {
            return 0;
        }

        var factor = 1 - (Math.Clamp(targetMarginPercent, 0, 95) / 100m);
        return Math.Ceiling(cost / factor / 100m) * 100m;
    }

    /// <summary>Estado del cierre de caja según la diferencia contado − esperado.</summary>
    public static string ClosingState(decimal? difference) => difference switch
    {
        null => "Sin contar",
        0 => "Cuadra",
        > 0 => "Sobra",
        _ => "Falta",
    };

    /// <summary>Estado de un insumo como en la hoja Insumos.</summary>
    public static string SupplyState(Supply s) =>
        s.LastCountAt is null && s.Stock == 0 ? "Sin contar" : s.NeedsRestock ? "Comprar ya" : "OK";

    /// <summary>
    /// Días que lleva sin pagar la deuda más antigua (primero en entrar, primero en pagarse).
    /// Devuelve null si no debe nada.
    /// </summary>
    public static int? OldestUnpaidDays(IEnumerable<CreditEntry> entries, DateOnly today, TimeZoneInfo tz)
    {
        var list = entries.OrderBy(e => e.At).ToList();
        var paid = list.Where(e => e.Kind == CreditKind.Abono).Sum(e => e.Amount);
        foreach (var charge in list.Where(e => e.Kind == CreditKind.Cargo))
        {
            if (paid >= charge.Amount)
            {
                paid -= charge.Amount;
                continue;
            }

            return today.DayNumber - StoreTime.LocalDate(charge.At, tz).DayNumber;
        }

        return null;
    }

    /// <summary>
    /// Reparto de la ganancia: un % va a pagar la inversión hasta cubrirla; el resto es salario.
    /// Cuando la inversión ya está pagada, toda la ganancia es salario.
    /// </summary>
    public static (decimal ToInvestment, decimal ToSalary) SplitProfit(decimal profit, decimal investmentLeft, decimal sharePercent)
    {
        if (profit <= 0)
        {
            return (0, 0);
        }

        var toInvestment = Math.Min(Math.Max(0, investmentLeft), Math.Round(profit * Math.Clamp(sharePercent, 0, 100) / 100m, 0));
        return (toInvestment, profit - toInvestment);
    }

    /// <summary>Proyección a fin de mes: lo que llevas + promedio por día de venta × días de venta que faltan.</summary>
    public static decimal Project(decimal soFar, int daysWithData, int remainingWorkDays) =>
        daysWithData <= 0 ? soFar : soFar + Math.Round(soFar / daysWithData * remainingWorkDays, 0);

    /// <summary>Rendimiento estimado de la Cajita Nu (interés compuesto diario efectivo anual).</summary>
    public static decimal NuYield(decimal balance, decimal annualPercent, int days)
    {
        if (balance <= 0 || annualPercent <= 0 || days <= 0)
        {
            return 0;
        }

        var factor = Math.Pow(1 + ((double)annualPercent / 100), days / 365.0) - 1;
        return Math.Round(balance * (decimal)factor, 0);
    }

    public static string PaymentLabel(StorePayment p) => p switch
    {
        StorePayment.Efectivo => "Efectivo",
        StorePayment.Nequi => "Nequi",
        StorePayment.LlaveNu => "Llave Nu",
        StorePayment.Daviplata => "Daviplata",
        StorePayment.Tarjeta => "Tarjeta",
        StorePayment.MercadoPago => "Mercado Pago",
        StorePayment.Fiado => "Fiado",
        StorePayment.Trueque => "Trueque",
        _ => "Cruce de cuentas",
    };

    public static string AccountLabel(StoreAccount a) => a switch
    {
        StoreAccount.Efectivo => "Efectivo",
        StoreAccount.CajitaNu => "Cajita Nu",
        StoreAccount.Tarjeta => "Tarjeta",
        StoreAccount.Daviplata => "Daviplata",
        _ => "Mercado Pago",
    };
}

internal static class StoreRules
{
    public static IEnumerable<Error> Text(string? value, string field, int max, bool required = false)
    {
        if (required && string.IsNullOrWhiteSpace(value))
        {
            yield return Error.Validation(field, "Este campo es obligatorio.");
        }

        if (value is not null && value.Length > max)
        {
            yield return Error.Validation(field, $"Máximo {max} caracteres.");
        }
    }

    public static IEnumerable<Error> Money(decimal value, string field, bool allowZero = false)
    {
        if (value < 0 || (!allowZero && value == 0) || value > 1_000_000_000)
        {
            yield return Error.Validation(field, "El valor no es válido.");
        }
    }

    public static IEnumerable<Error> Quantity(decimal value, string field)
    {
        if (value <= 0 || value > 1_000_000)
        {
            yield return Error.Validation(field, "La cantidad no es válida.");
        }
    }

    public static IEnumerable<Error> Date(DateOnly? date)
    {
        if (date is { } d && (d.Year < 2020 || d.Year > 2100))
        {
            yield return StoreErrors.InvalidDate;
        }
    }
}
