using Taffy.Domain.Common;

namespace Taffy.Domain.Errors;

/// <summary>Catálogo centralizado de errores de negocio.</summary>
public static class DomainErrors
{
    public static class Auth
    {
        public static readonly Error InvalidCredentials =
            Error.Unauthorized("Auth.InvalidCredentials", "Correo o contraseña incorrectos.");
        public static readonly Error LockedOut =
            Error.Forbidden("Auth.LockedOut", "Cuenta bloqueada temporalmente por intentos fallidos. Intenta más tarde.");
        public static readonly Error EmailInUse =
            Error.Conflict("Auth.EmailInUse", "Ya existe una cuenta con ese correo.");
        public static readonly Error InvalidRefreshToken =
            Error.Unauthorized("Auth.InvalidRefreshToken", "La sesión expiró. Inicia sesión de nuevo.");
        public static readonly Error UseAdminPortal =
            Error.Forbidden("Auth.UseAdminPortal", "Esta es una cuenta de administrador. Ingresa por el acceso de administración.");
        public static readonly Error UserInactive =
            Error.Forbidden("Auth.UserInactive", "La cuenta está desactivada.");
    }

    public static class Loyalty
    {
        public static readonly Error InvalidInstagram = Error.Validation("Loyalty.InvalidInstagram", "Escribe un usuario de Instagram válido, por ejemplo @tu_usuario.");
        public static readonly Error NoRequest = Error.Conflict("Loyalty.NoRequest", "Este cliente aún no ha registrado su Instagram.");
    }

    public static class Payment
    {
        public static readonly Error Disabled = Error.Validation("Payment.Disabled", "El pago en línea no está disponible en este momento.");
        public static readonly Error GatewayError = new("Payment.Gateway", "No pudimos conectar con Mercado Pago. Intenta de nuevo o paga al recibir.", ErrorType.Failure);
    }

    public static class Product
    {
        public static readonly Error NotFound = Error.NotFound("Product.NotFound", "El producto no existe.");
        public static readonly Error InvalidPrice = Error.Validation("Product.InvalidPrice", "El precio debe ser mayor que cero.");
        public static readonly Error NameRequired = Error.Validation("Product.NameRequired", "El nombre es obligatorio.");
        public static readonly Error SlugInUse = Error.Conflict("Product.SlugInUse", "Ya existe un producto con ese nombre.");
        public static readonly Error Unavailable = Error.Validation("Product.Unavailable", "Uno de los productos no está disponible.");
        public static readonly Error InvalidStock = Error.Validation("Product.InvalidStock", "La cantidad debe estar entre 0 y 100.000 (o vacía para sin límite).");

        public static Error OutOfStock(string name, int left) => Error.Conflict("Product.OutOfStock",
            left == 0 ? $"{name} se agotó." : $"Solo quedan {left} de {name}.");
    }

    public static class Category
    {
        public static readonly Error NotFound = Error.NotFound("Category.NotFound", "La categoría no existe.");
        public static readonly Error NameInUse = Error.Conflict("Category.NameInUse", "Ya existe una categoría con ese nombre.");
        public static readonly Error HasProducts = Error.Conflict("Category.HasProducts", "La categoría tiene platos. Muévelos o elimínalos primero.");
        public static readonly Error InvalidIcon = Error.Validation("Category.InvalidIcon", "Ícono inválido.");
    }

    public static class Order
    {
        public static readonly Error NotFound = Error.NotFound("Order.NotFound", "El pedido no existe.");
        public static readonly Error Empty = Error.Validation("Order.Empty", "El pedido debe tener al menos un producto.");
        public static readonly Error InvalidQuantity = Error.Validation("Order.InvalidQuantity", "La cantidad debe estar entre 1 y 50.");
        public static readonly Error AddressRequired = Error.Validation("Order.AddressRequired", "La dirección es obligatoria para domicilio.");
        public static readonly Error InvalidTransition = Error.Conflict("Order.InvalidTransition", "No se puede cambiar el pedido a ese estado.");
        public static readonly Error CannotCancel = Error.Conflict("Order.CannotCancel", "Este pedido ya no se puede cancelar.");
        public static readonly Error OutsideDeliveryZone = Error.Validation("Order.OutsideDeliveryZone",
            "Solo hacemos domicilios dentro de Facatativá. Si estás en otro municipio, puedes recoger tu pedido en el local.");
        public static readonly Error NeighborhoodRequired = Error.Validation("Order.NeighborhoodRequired", "Escribe el barrio de entrega.");
        public static readonly Error GuestContactRequired = Error.Validation("Order.GuestContactRequired", "Escribe tu nombre y celular para hacer el pedido.");
        public static readonly Error PaymentPending = Error.Conflict("Order.PaymentPending", "El pago en línea aún no está aprobado.");
        public static readonly Error NotOnlinePayment = Error.Conflict("Order.NotOnlinePayment", "Este pedido no es de pago en línea.");
        public static readonly Error AmountMismatch = Error.Conflict("Order.AmountMismatch", "El monto pagado no coincide con el total del pedido.");
        public static readonly Error AlreadyPaid = Error.Conflict("Order.AlreadyPaid", "Este pedido ya está pagado.");
    }
}
