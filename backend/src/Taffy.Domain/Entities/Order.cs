using Taffy.Domain.Common;
using Taffy.Domain.Enums;
using Taffy.Domain.Errors;

namespace Taffy.Domain.Entities;

public sealed class Order : AuditableEntity
{
    public const int MaxQuantityPerItem = 50;

    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedTransitions = new()
    {
        [OrderStatus.Pending] = [OrderStatus.Preparing, OrderStatus.Cancelled],
        [OrderStatus.Preparing] = [OrderStatus.Ready, OrderStatus.Cancelled],
        [OrderStatus.Ready] = [OrderStatus.Delivered],
        [OrderStatus.Delivered] = [],
        [OrderStatus.Cancelled] = [],
    };

    private readonly List<OrderItem> _items = [];

    private Order() { } // EF Core

    private Order(Guid? userId, GuestContact? guest, int number, string trackingCode, DeliveryType deliveryType,
        PaymentMethod paymentMethod, string? address, string? notes, decimal deliveryFee)
    {
        UserId = userId;
        GuestName = guest?.Name.Trim();
        GuestPhone = guest?.Phone.Trim();
        GuestEmail = string.IsNullOrWhiteSpace(guest?.Email) ? null : guest.Email.Trim().ToLowerInvariant();
        Number = number;
        TrackingCode = trackingCode;
        DeliveryType = deliveryType;
        PaymentMethod = paymentMethod;
        Address = address?.Trim();
        Notes = notes?.Trim();
        DeliveryFee = deliveryFee;
        Status = OrderStatus.Pending;
        PaymentStatus = paymentMethod == PaymentMethod.Online ? PaymentStatus.Pending : PaymentStatus.OnDelivery;
    }

    /// <summary>Null si el pedido lo hizo un invitado (sin cuenta).</summary>
    public Guid? UserId { get; private set; }
    public User? User { get; private set; }
    public string? GuestName { get; private set; }
    public string? GuestPhone { get; private set; }
    public string? GuestEmail { get; private set; }
    public int Number { get; private set; }

    /// <summary>Código secreto (128 bits) para consultar el pedido sin cuenta.</summary>
    public string TrackingCode { get; private set; } = string.Empty;
    public OrderStatus Status { get; private set; }
    public DeliveryType DeliveryType { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public PaymentStatus PaymentStatus { get; private set; }
    public string? PaymentReference { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }
    public string? Address { get; private set; }

    /// <summary>Barrio de entrega (los domicilios solo se hacen dentro de Facatativá).</summary>
    public string? Neighborhood { get; private set; }
    public string? AddressReference { get; private set; }
    public double? DeliveryLatitude { get; private set; }
    public double? DeliveryLongitude { get; private set; }
    public string? Notes { get; private set; }
    public decimal DeliveryFee { get; private set; }

    /// <summary>Comisión de la pasarela trasladada al cliente (solo pago en línea).</summary>
    public decimal PaymentFee { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyCollection<OrderItem> Items => _items;

    public bool IsGuest => UserId is null;
    public bool AwaitingOnlinePayment => PaymentMethod == PaymentMethod.Online && PaymentStatus != PaymentStatus.Approved;

    public static Result<Order> Create(Guid? userId, GuestContact? guest, int number, string trackingCode,
        DeliveryType deliveryType, PaymentMethod paymentMethod, string? address, string? notes, decimal deliveryFee)
    {
        if (userId is null && (guest is null || string.IsNullOrWhiteSpace(guest.Name) || string.IsNullOrWhiteSpace(guest.Phone)))
        {
            return DomainErrors.Order.GuestContactRequired;
        }

        if (deliveryType == DeliveryType.Delivery && string.IsNullOrWhiteSpace(address))
        {
            return DomainErrors.Order.AddressRequired;
        }

        var fee = deliveryType == DeliveryType.Delivery ? deliveryFee : 0m;
        return new Order(userId, userId is null ? guest : null, number, trackingCode, deliveryType, paymentMethod, address, notes, fee);
    }

    /// <summary>El precio se toma SIEMPRE del producto en el servidor, nunca del cliente.</summary>
    public Result AddItem(Product product, int quantity)
    {
        if (!product.IsAvailable)
        {
            return DomainErrors.Product.Unavailable;
        }

        if (quantity is < 1 or > MaxQuantityPerItem)
        {
            return DomainErrors.Order.InvalidQuantity;
        }

        var existing = _items.FirstOrDefault(i => i.ProductId == product.Id);
        if (existing is not null)
        {
            existing.Increase(quantity);
        }
        else
        {
            _items.Add(new OrderItem(Id, product.Id, product.Name, product.Price, quantity));
        }

        Recalculate();
        return Result.Success();
    }

    public void SetDeliveryLocation(string neighborhood, string? reference, double? latitude, double? longitude)
    {
        if (DeliveryType != DeliveryType.Delivery)
        {
            return;
        }

        Neighborhood = neighborhood.Trim();
        AddressReference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        DeliveryLatitude = latitude;
        DeliveryLongitude = longitude;
    }

    /// <summary>Base sobre la que se calcula la comisión: productos + domicilio.</summary>
    public decimal AmountBeforePaymentFee => Subtotal + DeliveryFee;

    public void ApplyPaymentFee(decimal fee)
    {
        PaymentFee = PaymentMethod == PaymentMethod.Online ? Math.Max(0, fee) : 0;
        Recalculate();
    }

    /// <summary>Confirma un pago aprobado por la pasarela. Idempotente.</summary>
    public Result MarkPaid(string reference, decimal amountPaid, DateTimeOffset now)
    {
        if (PaymentMethod != PaymentMethod.Online)
        {
            return DomainErrors.Order.NotOnlinePayment;
        }

        if (PaymentStatus == PaymentStatus.Approved)
        {
            return Result.Success();
        }

        // Defensa contra manipulación: el monto cobrado debe cubrir el total del pedido.
        if (amountPaid < Total)
        {
            return DomainErrors.Order.AmountMismatch;
        }

        PaymentStatus = PaymentStatus.Approved;
        PaymentReference = reference;
        PaidAt = now;
        return Result.Success();
    }

    public void MarkPaymentRejected(string reference)
    {
        if (PaymentMethod == PaymentMethod.Online && PaymentStatus != PaymentStatus.Approved)
        {
            PaymentStatus = PaymentStatus.Rejected;
            PaymentReference = reference;
        }
    }

    public void MarkPaymentRefunded(string reference)
    {
        if (PaymentStatus == PaymentStatus.Approved)
        {
            PaymentStatus = PaymentStatus.Refunded;
            PaymentReference = reference;
        }
    }

    public Result ChangeStatus(OrderStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
        {
            return DomainErrors.Order.InvalidTransition;
        }

        // Un pedido pagado en línea no pasa a cocina hasta que el pago esté aprobado.
        if (next != OrderStatus.Cancelled && AwaitingOnlinePayment)
        {
            return DomainErrors.Order.PaymentPending;
        }

        Status = next;
        return Result.Success();
    }

    public Result CancelByCustomer()
    {
        if (Status != OrderStatus.Pending || PaymentStatus == PaymentStatus.Approved)
        {
            return DomainErrors.Order.CannotCancel;
        }

        Status = OrderStatus.Cancelled;
        return Result.Success();
    }

    private void Recalculate()
    {
        Subtotal = _items.Sum(i => i.LineTotal);
        Total = Subtotal + DeliveryFee + PaymentFee;
    }
}

/// <summary>Datos de contacto de un cliente que compra sin cuenta.</summary>
public sealed record GuestContact(string Name, string Phone, string? Email);

public sealed class OrderItem : Entity
{
    private OrderItem() { } // EF Core

    internal OrderItem(Guid orderId, Guid productId, string productName, decimal unitPrice, int quantity)
    {
        OrderId = orderId;
        ProductId = productId;
        ProductName = productName;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    public Guid OrderId { get; private set; }
    public Guid ProductId { get; private set; }

    /// <summary>Copia del nombre y precio al momento de la compra (histórico inmutable).</summary>
    public string ProductName { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal LineTotal => UnitPrice * Quantity;

    internal void Increase(int quantity) => Quantity = Math.Min(Quantity + quantity, Order.MaxQuantityPerItem);
}
