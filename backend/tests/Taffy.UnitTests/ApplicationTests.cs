using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Common;
using Taffy.Application.Features.Auth;
using Taffy.Domain.Common;

namespace Taffy.UnitTests;

public class SlugTests
{
    [Theory]
    [InlineData("Patacón especial", "patacon-especial")]
    [InlineData("  Coca-Cola 400 ml ", "coca-cola-400-ml")]
    [InlineData("Ñame & Café!!", "name-cafe")]
    public void Genera_slugs_limpios(string input, string expected) => Assert.Equal(expected, Slug.From(input));
}

public class RulesTests
{
    [Theory]
    [InlineData("corta1")]
    [InlineData("soloLetrasLargas")]
    [InlineData("1234567890123")]
    [InlineData("juanito2024abc")]
    public void Rechaza_contrasenas_debiles(string password) =>
        Assert.NotEmpty(Rules.Password(password, "juanito@mail.com"));

    [Fact]
    public void Acepta_contrasena_valida() =>
        Assert.Empty(Rules.Password("Empanada-con-aji-7", "ana@mail.com"));

    [Theory]
    [InlineData("no-es-correo")]
    [InlineData("ana@")]
    [InlineData("")]
    public void Rechaza_correos_invalidos(string email) => Assert.NotEmpty(Rules.Email(email));
}

public class PaymentFeeTests
{
    private sealed class Settings(bool pass = true) : Taffy.Application.Abstractions.Services.IPaymentSettings
    {
        public bool OnlineEnabled => true;
        public decimal FeePercent => 3.29m;
        public decimal FeeFixed => 800m;
        public decimal FeeVatPercent => 19m;
        public bool PassFeeToCustomer => pass;
    }

    [Theory]
    [InlineData(24000)]
    [InlineData(5000)]
    [InlineData(150000)]
    public void La_comision_cubre_lo_que_cobra_Mercado_Pago(decimal amount)
    {
        var fee = Taffy.Application.Features.Orders.PaymentFeeCalculator.Calculate(amount, new Settings());
        var total = amount + fee;
        var mercadoPagoCharges = ((total * 0.0329m) + 800m) * 1.19m;

        // Al negocio le llega al menos el valor del pedido, y el redondeo no pasa de $100.
        Assert.True(total - mercadoPagoCharges >= amount);
        Assert.True(total - mercadoPagoCharges - amount < 100m);
        Assert.Equal(0, fee % 100);
    }

    [Fact]
    public void Si_el_negocio_asume_la_comision_el_cliente_no_paga_extra() =>
        Assert.Equal(0, Taffy.Application.Features.Orders.PaymentFeeCalculator.Calculate(24000, new Settings(pass: false)));
}

public class DeliveryZoneTests
{
    private static readonly Taffy.Application.Features.Orders.DeliveryZonePolicy Zone = new(
        new Taffy.Application.Features.Orders.DeliveryZoneSettings("Facatativá", 4.81367, -74.35453, 5,
            ["Madrid", "Mosquera", "Funza", "El Rosal", "Bogotá D.C."]));

    [Fact]
    public void Acepta_direccion_en_Facatativa() =>
        Assert.True(Zone.Accepts("Cra. 15 # 4C-23", "El Bosque", "por la malla del batallón", null, null));

    [Theory]
    [InlineData("Calle 5 # 3-20, Madrid", "Centro")]
    [InlineData("Cra 7 #10-11", "Mosquera centro")]
    [InlineData("Av. 19 # 100-20", "Bogotá D.C.")]
    [InlineData("Calle 1", "el rosal")]
    public void Rechaza_otros_municipios(string address, string neighborhood) =>
        Assert.False(Zone.Accepts(address, neighborhood, null, null, null));

    [Fact]
    public void Ubicacion_dentro_del_radio_se_acepta() =>
        Assert.True(Zone.Accepts("Cra. 15 # 4C-23", "El Bosque", null, 4.8100, -74.3540));

    [Fact]
    public void Ubicacion_en_Madrid_se_rechaza_aunque_la_direccion_no_lo_diga() =>
        Assert.False(Zone.Accepts("Calle 7 # 5-10", "Centro", null, 4.7327, -74.2640));
}

public class SecurityRulesTests
{
    private static readonly TimeZoneInfo Bogota = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");

    [Fact]
    public void Solo_un_sello_por_dia_aunque_haya_varios_pedidos()
    {
        var mismoDia = new[]
        {
            new DateTimeOffset(2026, 12, 3, 13, 0, 0, TimeSpan.Zero),  // 8:00 a.m. Colombia
            new DateTimeOffset(2026, 12, 3, 18, 0, 0, TimeSpan.Zero),  // 1:00 p.m.
            new DateTimeOffset(2026, 12, 4, 0, 30, 0, TimeSpan.Zero),  // 7:30 p.m. del 3 en Colombia
        };
        var otroDia = new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero);

        Assert.Equal(1, Taffy.Application.Features.Orders.LoyaltyRules.CountStamps(mismoDia, Bogota));
        Assert.Equal(2, Taffy.Application.Features.Orders.LoyaltyRules.CountStamps([.. mismoDia, otroDia], Bogota));
    }

    [Fact]
    public void El_registro_no_permite_elegir_rol() =>
        Assert.Null(typeof(RegisterCommand).GetProperty("Role"));

    [Fact]
    public void El_pedido_no_recibe_precios_del_cliente()
    {
        Assert.Null(typeof(Taffy.Application.Features.Orders.CreateOrderItem).GetProperty("Price"));
        Assert.Null(typeof(Taffy.Application.Features.Orders.CreateOrderItem).GetProperty("UnitPrice"));
        Assert.Null(typeof(Taffy.Application.Features.Orders.CreateOrderCommand).GetProperty("Total"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1000)]
    public void Cantidades_negativas_o_absurdas_se_rechazan(int qty)
    {
        var validator = new Taffy.Application.Features.Orders.CreateOrderValidator();
        var cmd = new Taffy.Application.Features.Orders.CreateOrderCommand(
            [new(Guid.NewGuid(), qty)], Taffy.Domain.Enums.DeliveryType.Pickup, Taffy.Domain.Enums.PaymentMethod.Cash, null, null);
        Assert.NotEmpty(validator.Validate(cmd));
    }
}

public class SenderTests
{
    private sealed class FakeProvider(object? validators, object? handler) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType.IsGenericType && serviceType.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? validators : handler;
    }

    private sealed class CountingHandler : IRequestHandler<LoginCommand, AuthResult>
    {
        public int Calls { get; private set; }

        public Task<Result<AuthResult>> Handle(LoginCommand request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result.Failure<AuthResult>(Error.Unauthorized("x", "x")));
        }
    }

    [Fact]
    public async Task No_llama_al_handler_si_la_validacion_falla()
    {
        var handler = new CountingHandler();
        var validators = new IValidator<LoginCommand>[] { new LoginValidator() };
        var sender = new Sender(new FakeProvider(validators, handler));

        var result = await sender.Send(new LoginCommand("", ""), TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Llama_al_handler_si_la_peticion_es_valida()
    {
        var handler = new CountingHandler();
        var validators = new IValidator<LoginCommand>[] { new LoginValidator() };
        var sender = new Sender(new FakeProvider(validators, handler));

        await sender.Send(new LoginCommand("ana@mail.com", "Empanada-con-aji-7"), TestContext.Current.CancellationToken);

        Assert.Equal(1, handler.Calls);
    }
}
