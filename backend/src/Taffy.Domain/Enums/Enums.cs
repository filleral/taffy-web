namespace Taffy.Domain.Enums;

public enum UserRole
{
    Customer = 0,
    Admin = 1,
}

public enum OrderStatus
{
    Pending = 0,
    Preparing = 1,
    Ready = 2,
    Delivered = 3,
    Cancelled = 4,
}

public enum PaymentMethod
{
    Cash = 0,
    Nequi = 1,
    LlaveNu = 2,

    /// <summary>Pago en línea con Mercado Pago (tarjeta, PSE, etc.).</summary>
    Online = 3,
}

public enum PaymentStatus
{
    /// <summary>Se paga al recibir (efectivo, Nequi o Llave Nu).</summary>
    OnDelivery = 0,
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Refunded = 4,
}

/// <summary>Estado de la tarjeta de sellos: se activa solo cuando el cliente sigue a @comidas_taffy en Instagram.</summary>
public enum LoyaltyStatus
{
    Inactive = 0,
    PendingVerification = 1,
    Active = 2,
    Rejected = 3,
}

/// <summary>Puerta de entrada del login: clientes y administradores entran por lugares distintos.</summary>
public enum LoginPortal
{
    Customer = 0,
    Admin = 1,
}

public enum DeliveryType
{
    Pickup = 0,
    Delivery = 1,
}
