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

    private Order(Guid userId, int number, DeliveryType deliveryType, PaymentMethod paymentMethod,
        string? address, string? notes, decimal deliveryFee)
    {
        UserId = userId;
        Number = number;
        DeliveryType = deliveryType;
        PaymentMethod = paymentMethod;
        Address = address?.Trim();
        Notes = notes?.Trim();
        DeliveryFee = deliveryFee;
        Status = OrderStatus.Pending;
    }

    public Guid UserId { get; private set; }
    public User? User { get; private set; }
    public int Number { get; private set; }
    public OrderStatus Status { get; private set; }
    public DeliveryType DeliveryType { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public string? Address { get; private set; }
    public string? Notes { get; private set; }
    public decimal DeliveryFee { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyCollection<OrderItem> Items => _items;

    public static Result<Order> Create(Guid userId, int number, DeliveryType deliveryType, PaymentMethod paymentMethod,
        string? address, string? notes, decimal deliveryFee)
    {
        if (deliveryType == DeliveryType.Delivery && string.IsNullOrWhiteSpace(address))
        {
            return DomainErrors.Order.AddressRequired;
        }

        var fee = deliveryType == DeliveryType.Delivery ? deliveryFee : 0m;
        return new Order(userId, number, deliveryType, paymentMethod, address, notes, fee);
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

    public Result ChangeStatus(OrderStatus next)
    {
        if (!AllowedTransitions[Status].Contains(next))
        {
            return DomainErrors.Order.InvalidTransition;
        }

        Status = next;
        return Result.Success();
    }

    public Result CancelByCustomer()
    {
        if (Status != OrderStatus.Pending)
        {
            return DomainErrors.Order.CannotCancel;
        }

        Status = OrderStatus.Cancelled;
        return Result.Success();
    }

    private void Recalculate()
    {
        Subtotal = _items.Sum(i => i.LineTotal);
        Total = Subtotal + DeliveryFee;
    }
}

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
