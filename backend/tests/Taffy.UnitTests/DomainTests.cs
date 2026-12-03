using Taffy.Domain.Entities;
using Taffy.Domain.Enums;
using Taffy.Domain.Errors;

namespace Taffy.UnitTests;

public class OrderTests
{
    private static Product NewProduct(decimal price, bool available = true)
    {
        var product = Product.Create(Guid.NewGuid(), "Hamburguesa", "hamburguesa", null, price).Value;
        product.SetAvailability(available);
        return product;
    }

    [Fact]
    public void AddItem_usa_el_precio_del_servidor_y_calcula_total_con_domicilio()
    {
        var order = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Delivery, PaymentMethod.Nequi, "Calle 1", null, 5000).Value;

        order.AddItem(NewProduct(9000), 2);
        order.AddItem(NewProduct(3000), 1);

        Assert.Equal(21000, order.Subtotal);
        Assert.Equal(26000, order.Total);
    }

    [Fact]
    public void Recoger_en_local_no_cobra_domicilio()
    {
        var order = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Pickup, PaymentMethod.Cash, null, null, 5000).Value;
        order.AddItem(NewProduct(9000), 1);

        Assert.Equal(0, order.DeliveryFee);
        Assert.Equal(9000, order.Total);
    }

    [Fact]
    public void Domicilio_sin_direccion_falla()
    {
        var result = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Delivery, PaymentMethod.Cash, " ", null, 5000);

        Assert.True(result.IsFailure);
        Assert.Equal(DomainErrors.Order.AddressRequired, result.Error);
    }

    [Fact]
    public void Producto_agotado_no_se_puede_pedir()
    {
        var order = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Pickup, PaymentMethod.Cash, null, null, 0).Value;

        var result = order.AddItem(NewProduct(9000, available: false), 1);

        Assert.Equal(DomainErrors.Product.Unavailable, result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void Cantidad_fuera_de_rango_falla(int quantity)
    {
        var order = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Pickup, PaymentMethod.Cash, null, null, 0).Value;

        Assert.Equal(DomainErrors.Order.InvalidQuantity, order.AddItem(NewProduct(1000), quantity).Error);
    }

    [Fact]
    public void Transiciones_de_estado_validas_e_invalidas()
    {
        var order = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Pickup, PaymentMethod.Cash, null, null, 0).Value;

        Assert.True(order.ChangeStatus(OrderStatus.Preparing).IsSuccess);
        Assert.True(order.ChangeStatus(OrderStatus.Ready).IsSuccess);
        Assert.True(order.ChangeStatus(OrderStatus.Cancelled).IsFailure);
        Assert.True(order.ChangeStatus(OrderStatus.Delivered).IsSuccess);
    }

    [Fact]
    public void Invitado_sin_nombre_o_celular_falla()
    {
        var result = Order.Create(null, new GuestContact("", "3001234567", null), 1001, "codigo-seguro-1234567",
            DeliveryType.Pickup, PaymentMethod.Cash, null, null, 0);

        Assert.Equal(DomainErrors.Order.GuestContactRequired, result.Error);
    }

    [Fact]
    public void Invitado_con_datos_crea_pedido_sin_usuario()
    {
        var order = Order.Create(null, new GuestContact("Ana", "3001234567", "ANA@mail.com"), 1001, "codigo-seguro-1234567",
            DeliveryType.Pickup, PaymentMethod.Cash, null, null, 0).Value;

        Assert.True(order.IsGuest);
        Assert.Equal("ana@mail.com", order.GuestEmail);
        Assert.Equal(PaymentStatus.OnDelivery, order.PaymentStatus);
    }

    [Fact]
    public void Pago_en_linea_suma_comision_y_bloquea_cocina_hasta_aprobar()
    {
        var order = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Pickup, PaymentMethod.Online, null, null, 0).Value;
        order.AddItem(NewProduct(24000), 1);
        order.ApplyPaymentFee(2000);

        Assert.Equal(26000, order.Total);
        Assert.Equal(PaymentStatus.Pending, order.PaymentStatus);
        Assert.Equal(DomainErrors.Order.PaymentPending, order.ChangeStatus(OrderStatus.Preparing).Error);

        Assert.Equal(DomainErrors.Order.AmountMismatch, order.MarkPaid("123", 25000, DateTimeOffset.UtcNow).Error);
        Assert.True(order.MarkPaid("123", 26000, DateTimeOffset.UtcNow).IsSuccess);
        Assert.True(order.MarkPaid("123", 26000, DateTimeOffset.UtcNow).IsSuccess); // idempotente
        Assert.True(order.ChangeStatus(OrderStatus.Preparing).IsSuccess);
    }

    [Fact]
    public void Pedido_pagado_no_se_puede_cancelar_por_el_cliente()
    {
        var order = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Pickup, PaymentMethod.Online, null, null, 0).Value;
        order.AddItem(NewProduct(10000), 1);
        order.MarkPaid("1", 10000, DateTimeOffset.UtcNow);

        Assert.Equal(DomainErrors.Order.CannotCancel, order.CancelByCustomer().Error);
    }

    [Fact]
    public void Cliente_solo_cancela_pedidos_pendientes()
    {
        var order = Order.Create(Guid.NewGuid(), null, 1001, "codigo-seguro-1234567", DeliveryType.Pickup, PaymentMethod.Cash, null, null, 0).Value;
        order.ChangeStatus(OrderStatus.Preparing);

        Assert.Equal(DomainErrors.Order.CannotCancel, order.CancelByCustomer().Error);
    }
}

public class ProductStockTests
{
    private static Product New(decimal price = 9000) =>
        Product.Create(Guid.NewGuid(), "Hamburguesa", "hamburguesa", null, price).Value;

    [Fact]
    public void Sin_limite_no_descuenta()
    {
        var p = New();
        Assert.True(p.DecreaseStock(100).IsSuccess);
        Assert.Null(p.Stock);
    }

    [Fact]
    public void Al_llegar_a_cero_queda_agotado_y_al_devolver_vuelve()
    {
        var p = New();
        p.SetStock(3);

        Assert.True(p.DecreaseStock(3).IsSuccess);
        Assert.Equal(0, p.Stock);
        Assert.False(p.IsAvailable);

        p.IncreaseStock(2);
        Assert.Equal(2, p.Stock);
        Assert.True(p.IsAvailable);
    }

    [Fact]
    public void No_vende_mas_de_lo_que_hay()
    {
        var p = New();
        p.SetStock(2);
        Assert.Equal("Product.OutOfStock", p.DecreaseStock(3).Error.Code);
        Assert.Equal(2, p.Stock);
    }

    [Fact]
    public void Inventario_negativo_no_se_permite() =>
        Assert.Equal(DomainErrors.Product.InvalidStock, New().SetStock(-5).Error);

    [Fact]
    public void Eliminar_oculta_el_plato_y_libera_el_nombre()
    {
        var p = New();
        p.Delete(DateTimeOffset.UtcNow);

        Assert.True(p.IsDeleted);
        Assert.False(p.IsAvailable);
        Assert.NotEqual("hamburguesa", p.Slug);
    }

    [Fact]
    public void Precio_invalido_se_rechaza() =>
        Assert.Equal(DomainErrors.Product.InvalidPrice, New().ChangePrice(0).Error);
}

public class UserTests
{
    [Fact]
    public void Se_bloquea_tras_cinco_intentos_fallidos()
    {
        var now = DateTimeOffset.UtcNow;
        var user = new User("Ana", "ANA@Mail.com ", null, "hash", UserRole.Customer);

        for (var i = 0; i < User.MaxFailedAttempts; i++)
        {
            user.RegisterFailedLogin(now);
        }

        Assert.Equal("ana@mail.com", user.Email);
        Assert.True(user.IsLockedOut(now));
        Assert.False(user.IsLockedOut(now.Add(User.LockoutDuration).AddSeconds(1)));
    }

    [Fact]
    public void Revocar_familia_invalida_todos_sus_tokens()
    {
        var now = DateTimeOffset.UtcNow;
        var user = new User("Ana", "ana@mail.com", null, "hash", UserRole.Customer);
        var a = user.AddRefreshToken("h1", "fam", now.AddDays(7), now, null);
        var b = user.AddRefreshToken("h2", "fam", now.AddDays(7), now, null);
        var other = user.AddRefreshToken("h3", "otra", now.AddDays(7), now, null);

        user.RevokeFamily("fam", now, "test");

        Assert.False(a.IsActive(now));
        Assert.False(b.IsActive(now));
        Assert.True(other.IsActive(now));
    }

    [Theory]
    [InlineData("@Comidas_Taffy ", "comidas_taffy")]
    [InlineData("ana.perez", "ana.perez")]
    [InlineData("con espacio", null)]
    [InlineData(".punto", null)]
    [InlineData("https://instagram.com/x", null)]
    public void Normaliza_usuarios_de_instagram(string input, string? expected) =>
        Assert.Equal(expected, User.NormalizeInstagram(input));

    [Fact]
    public void Tarjeta_de_sellos_solo_se_activa_tras_verificar_instagram()
    {
        var now = DateTimeOffset.UtcNow;
        var user = new User("Ana", "ana@mail.com", null, "hash", UserRole.Customer);

        Assert.Equal(LoyaltyStatus.Inactive, user.LoyaltyStatus);
        Assert.Equal(DomainErrors.Loyalty.NoRequest, user.ApproveLoyalty(now).Error);

        Assert.True(user.RequestLoyalty("@ana_perez").IsSuccess);
        Assert.Equal(LoyaltyStatus.PendingVerification, user.LoyaltyStatus);
        Assert.Null(user.LoyaltyActivatedAt);

        Assert.True(user.ApproveLoyalty(now).IsSuccess);
        Assert.Equal(LoyaltyStatus.Active, user.LoyaltyStatus);
        Assert.Equal(now, user.LoyaltyActivatedAt);
    }

    [Fact]
    public void Cambiar_contrasena_rota_el_security_stamp()
    {
        var user = new User("Ana", "ana@mail.com", null, "hash", UserRole.Customer);
        var stamp = user.SecurityStamp;

        user.ChangePassword("nuevo");

        Assert.NotEqual(stamp, user.SecurityStamp);
    }
}
