using Taffy.Application.Features.Store;
using Taffy.Domain.Entities;

namespace Taffy.UnitTests;

public class StoreMathTests
{
    private static readonly TimeZoneInfo Bogota = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");

    [Fact]
    public void Costo_de_receta_suma_cantidad_por_costo_unitario()
    {
        var masa = new Supply("Masa", "disco", 5000, 15, 15);     // $333,33 c/u
        var carne = new Supply("Carne molida", "g", 24000, 1000, 500); // $24/g
        var productId = Guid.NewGuid();
        var recipe = new[] { new RecipeItem(productId, masa.Id, 1), new RecipeItem(productId, carne.Id, 25) };
        var supplies = new Dictionary<Guid, Supply> { [masa.Id] = masa, [carne.Id] = carne };

        Assert.Equal(933, StoreMath.RecipeCost(recipe, supplies)); // 333,33 + 600
    }

    [Theory]
    [InlineData(1266, 55, 2900)]   // 1266 / 0,45 = 2813 → 2900
    [InlineData(1000, 35, 1600)]   // 1000 / 0,65 = 1538 → 1600
    [InlineData(0, 55, 0)]
    public void Precio_recomendado_redondea_hacia_arriba_a_100(decimal cost, decimal margin, decimal expected) =>
        Assert.Equal(expected, StoreMath.RecommendedPrice(cost, margin));

    [Fact]
    public void Margen_es_sobre_el_precio_de_venta() => Assert.Equal(57.8m, StoreMath.Margin(3000, 1266));

    [Theory]
    [InlineData(null, "Sin contar")]
    [InlineData(0, "Cuadra")]
    [InlineData(500, "Sobra")]
    [InlineData(-200, "Falta")]
    public void Estado_del_cierre(int? diff, string expected) => Assert.Equal(expected, StoreMath.ClosingState(diff));

    [Fact]
    public void Reparto_de_ganancia_paga_inversion_hasta_cubrirla()
    {
        Assert.Equal((50_000m, 50_000m), StoreMath.SplitProfit(100_000, 360_000, 50));
        Assert.Equal((20_000m, 80_000m), StoreMath.SplitProfit(100_000, 20_000, 50)); // solo faltaban 20.000
        Assert.Equal((0m, 0m), StoreMath.SplitProfit(-5_000, 360_000, 50));
    }

    [Fact]
    public void Proyeccion_suma_el_promedio_por_los_dias_que_faltan()
    {
        Assert.Equal(1_000_000, StoreMath.Project(400_000, 4, 6)); // 100.000/día × 6 días más
        Assert.Equal(400_000, StoreMath.Project(400_000, 0, 6));
    }

    [Fact]
    public void Dias_de_venta_no_cuentan_el_dia_de_descanso()
    {
        // Diciembre 2026: 31 días, 4 lunes (7, 14, 21, 28).
        Assert.Equal(27, StoreTime.WorkDays(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), DayOfWeek.Monday));
    }

    [Fact]
    public void Rango_del_dia_local_se_convierte_a_utc()
    {
        var (from, to) = StoreTime.Range(new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 3), Bogota);
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 5, 0, 0, TimeSpan.Zero), from);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 5, 0, 0, TimeSpan.Zero), to);
        // 11 p. m. en Bogotá sigue siendo el mismo día aunque en UTC ya sea el siguiente.
        Assert.Equal(new DateOnly(2026, 12, 3), StoreTime.LocalDate(new DateTimeOffset(2026, 12, 4, 4, 0, 0, TimeSpan.Zero), Bogota));
    }

    [Fact]
    public void Fiado_mas_antiguo_sin_pagar_usa_primero_en_entrar()
    {
        var day1 = new DateTimeOffset(2026, 11, 1, 17, 0, 0, TimeSpan.Zero);
        var entries = new[]
        {
            new CreditEntry("Ana", CreditKind.Cargo, 5000, day1, null, null, null),
            new CreditEntry("Ana", CreditKind.Cargo, 3000, day1.AddDays(5), null, null, null),
            new CreditEntry("Ana", CreditKind.Abono, 5000, day1.AddDays(6), StorePayment.Nequi, null, null),
        };

        // La primera deuda ya se pagó: la más antigua pendiente es la del día 6.
        Assert.Equal(25, StoreMath.OldestUnpaidDays(entries, new DateOnly(2026, 12, 1), Bogota));
        Assert.Null(StoreMath.OldestUnpaidDays(entries.Take(1).Append(entries[2]), new DateOnly(2026, 12, 1), Bogota));
    }

    [Fact]
    public void Rendimiento_nu_es_cero_sin_saldo_y_positivo_con_saldo()
    {
        Assert.Equal(0, StoreMath.NuYield(0, 9.25m, 30));
        Assert.InRange(StoreMath.NuYield(1_000_000, 9.25m, 365), 92_400, 92_600);
    }

    [Fact]
    public void Metodo_de_pago_va_a_su_cuenta()
    {
        Assert.Equal(StoreAccount.Efectivo, StoreMoney.AccountFor(StorePayment.Efectivo));
        Assert.Equal(StoreAccount.CajitaNu, StoreMoney.AccountFor(StorePayment.Nequi));
        Assert.Equal(StoreAccount.CajitaNu, StoreMoney.AccountFor(StorePayment.LlaveNu));
        Assert.Null(StoreMoney.AccountFor(StorePayment.Fiado));
    }
}

public class StoreDomainTests
{
    [Fact]
    public void Compra_suma_paquetes_al_stock_y_actualiza_precio()
    {
        var gaseosa = new Supply("Gaseosa 250 ml", "und", 16000, 12, 6);
        gaseosa.AddPurchase(2, 17000);

        Assert.Equal(24, gaseosa.Stock);
        Assert.Equal(17000, gaseosa.PackPrice);
        Assert.False(gaseosa.NeedsRestock);

        gaseosa.Consume(20);
        Assert.True(gaseosa.NeedsRestock);
    }

    [Fact]
    public void Venta_calcula_total_y_costo()
    {
        var sale = new Sale(DateTimeOffset.UtcNow, SaleChannel.Local, StorePayment.Efectivo, null, null);
        sale.AddLine(Guid.NewGuid(), "Empanada", "Empanadas", 3, 9000, 3000, 1266);
        sale.AddLine(null, "Gomas", "Otros", 1, 3500, 3500, 0);

        Assert.Equal(12500, sale.Total);
        Assert.Equal(3798, sale.Cost);
    }

    [Fact]
    public void Gasto_fijo_se_lleva_a_mes()
    {
        Assert.Equal(110_000, new FixedCost("Gas", 110_000, 30).Monthly);
        Assert.Equal(220_000, new FixedCost("Gas", 110_000, 15).Monthly);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0 }, "image/png")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 2, 3, 4, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 }, null)] // <svg: no se acepta (puede llevar scripts)
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38 }, null)] // GIF
    public void Formato_de_imagen_se_detecta_por_contenido(byte[] data, string? expected) =>
        Assert.Equal(expected, ImageFormat.Detect(data));

    [Fact]
    public void Validador_de_foto_rechaza_archivos_que_no_son_imagen()
    {
        var validator = new UploadProductImageValidator();
        Assert.NotEmpty(validator.Validate(new UploadProductImageCommand(Guid.NewGuid(), "<script>alert(1)</script>"u8.ToArray())));
        Assert.Empty(validator.Validate(new UploadProductImageCommand(Guid.NewGuid(), [0xFF, 0xD8, 0xFF, 0xE0, 0, 0])));
        Assert.NotEmpty(validator.Validate(new UploadProductImageCommand(Guid.NewGuid(), [0xFF, 0xD8, 0xFF, .. new byte[ProductImage.MaxBytes]])));
    }

    [Theory]
    [InlineData("Fiado pagado", StorePayment.Efectivo)]
    [InlineData("LLAVE NU", StorePayment.LlaveNu)]
    [InlineData("Cruce de cuentas", StorePayment.CruceDeCuentas)]
    [InlineData("bitcoin", null)]
    public void Importacion_reconoce_metodos_del_excel(string text, StorePayment? expected) =>
        Assert.Equal(expected, ImportText.Payment(text));

    [Fact]
    public void Importacion_clasifica_movimientos_propios()
    {
        Assert.Equal(OwnMovementKind.Salario, ImportText.MovementKind("Sueldo de Fille (quincena 15/11)", StoreAccount.CajitaNu, null));
        Assert.Equal(OwnMovementKind.PagoInversion, ImportText.MovementKind("Pago de la inversión inicial a Fille", StoreAccount.CajitaNu, null));
        Assert.Equal(OwnMovementKind.Traslado, ImportText.MovementKind("Cambio a Nu", StoreAccount.Efectivo, StoreAccount.CajitaNu));
        Assert.Equal(OwnMovementKind.Ajuste, ImportText.MovementKind("Faltante del cierre 05/11", StoreAccount.Efectivo, null));
        Assert.Equal(OwnMovementKind.Aporte, ImportText.MovementKind("Plata de la alcancía", null, StoreAccount.Efectivo));
    }
}

public class ConsentTests
{
    [Fact]
    public void Registro_exige_aceptar_la_politica_de_datos()
    {
        var validator = new Taffy.Application.Features.Auth.RegisterValidator();
        var without = validator.Validate(new Taffy.Application.Features.Auth.RegisterCommand("Ana Pérez", "ana@correo.co", null, "Empanada-2026-Faca"));
        var with = validator.Validate(new Taffy.Application.Features.Auth.RegisterCommand("Ana Pérez", "ana@correo.co", null, "Empanada-2026-Faca", true));

        Assert.Contains(without, e => e.Code == "acceptedPolicies");
        Assert.DoesNotContain(with, e => e.Code == "acceptedPolicies");
    }

    [Fact]
    public void Consentimiento_guarda_version_y_normaliza_el_sujeto()
    {
        var c = new PolicyConsent("  ANA@Correo.co ", Guid.NewGuid(), null, "registro", DateTimeOffset.UtcNow, "203.0.113.9");
        Assert.Equal("ana@correo.co", c.Subject);
        Assert.Equal(PolicyConsent.CurrentVersion, c.PolicyVersion);
    }
}
