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
        public static readonly Error UserInactive =
            Error.Forbidden("Auth.UserInactive", "La cuenta está desactivada.");
    }

    public static class Product
    {
        public static readonly Error NotFound = Error.NotFound("Product.NotFound", "El producto no existe.");
        public static readonly Error InvalidPrice = Error.Validation("Product.InvalidPrice", "El precio debe ser mayor que cero.");
        public static readonly Error NameRequired = Error.Validation("Product.NameRequired", "El nombre es obligatorio.");
        public static readonly Error SlugInUse = Error.Conflict("Product.SlugInUse", "Ya existe un producto con ese nombre.");
        public static readonly Error Unavailable = Error.Validation("Product.Unavailable", "Uno de los productos no está disponible.");
    }

    public static class Category
    {
        public static readonly Error NotFound = Error.NotFound("Category.NotFound", "La categoría no existe.");
    }

    public static class Order
    {
        public static readonly Error NotFound = Error.NotFound("Order.NotFound", "El pedido no existe.");
        public static readonly Error Empty = Error.Validation("Order.Empty", "El pedido debe tener al menos un producto.");
        public static readonly Error InvalidQuantity = Error.Validation("Order.InvalidQuantity", "La cantidad debe estar entre 1 y 50.");
        public static readonly Error AddressRequired = Error.Validation("Order.AddressRequired", "La dirección es obligatoria para domicilio.");
        public static readonly Error InvalidTransition = Error.Conflict("Order.InvalidTransition", "No se puede cambiar el pedido a ese estado.");
        public static readonly Error CannotCancel = Error.Conflict("Order.CannotCancel", "Este pedido ya no se puede cancelar.");
    }
}
