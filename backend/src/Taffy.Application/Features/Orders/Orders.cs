using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Security;
using Taffy.Application.Abstractions.Services;
using Taffy.Application.Common;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Enums;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Orders;

public sealed record OrderItemDto(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record OrderDto(
    Guid Id,
    int Number,
    string TrackingCode,
    string Status,
    string DeliveryType,
    string PaymentMethod,
    string PaymentStatus,
    string? Address,
    string? Neighborhood,
    string? AddressReference,
    string? Notes,
    decimal Subtotal,
    decimal DeliveryFee,
    decimal PaymentFee,
    decimal Total,
    DateTimeOffset CreatedAt,
    string? CustomerName,
    string? CustomerPhone,
    bool IsGuest,
    IReadOnlyList<OrderItemDto> Items);

/// <summary>Respuesta al crear: si el pago es en línea, trae la URL de Mercado Pago.</summary>
public sealed record CreateOrderResult(OrderDto Order, string? CheckoutUrl);

internal static class OrderMapping
{
    public static OrderDto ToDto(this Order o, bool includeContact = true) => new(
        o.Id, o.Number, o.TrackingCode, o.Status.ToString(), o.DeliveryType.ToString(), o.PaymentMethod.ToString(),
        o.PaymentStatus.ToString(), o.Address, o.Neighborhood, o.AddressReference, o.Notes, o.Subtotal, o.DeliveryFee, o.PaymentFee, o.Total, o.CreatedAt,
        o.User?.FullName ?? o.GuestName,
        includeContact ? o.User?.Phone ?? o.GuestPhone : null,
        o.IsGuest,
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal)).ToList());
}

// ---------- Crear pedido (con cuenta o como invitado) ----------

public sealed record CreateOrderItem(Guid ProductId, int Quantity);

public sealed record GuestRequest(string Name, string Phone, string? Email);

public sealed record CreateOrderCommand(
    IReadOnlyList<CreateOrderItem> Items,
    DeliveryType DeliveryType,
    PaymentMethod PaymentMethod,
    string? Address,
    string? Notes,
    GuestRequest? Guest = null,
    string? Neighborhood = null,
    string? AddressReference = null,
    double? Latitude = null,
    double? Longitude = null,
    bool AcceptedPolicies = false) : ICommand<CreateOrderResult>;

internal sealed class CreateOrderValidator : IValidator<CreateOrderCommand>
{
    public IEnumerable<Error> Validate(CreateOrderCommand r)
    {
        if (r.Items is null || r.Items.Count == 0)
        {
            yield return DomainErrors.Order.Empty;
            yield break;
        }

        if (r.Items.Count > 40)
        {
            yield return Error.Validation("items", "Máximo 40 productos distintos por pedido.");
        }

        if (r.Items.Any(i => i.Quantity is < 1 or > Order.MaxQuantityPerItem))
        {
            yield return DomainErrors.Order.InvalidQuantity;
        }

        if (!Enum.IsDefined(r.DeliveryType) || !Enum.IsDefined(r.PaymentMethod))
        {
            yield return Error.Validation("order", "Tipo de entrega o forma de pago inválidos.");
        }

        foreach (var e in Rules.MaxLength(r.Address, "address", 250)) { yield return e; }
        foreach (var e in Rules.MaxLength(r.Notes, "notes", 500)) { yield return e; }
        foreach (var e in Rules.MaxLength(r.Neighborhood, "neighborhood", 80)) { yield return e; }
        foreach (var e in Rules.MaxLength(r.AddressReference, "addressReference", 200)) { yield return e; }

        if (r.DeliveryType == DeliveryType.Delivery && string.IsNullOrWhiteSpace(r.Neighborhood))
        {
            yield return DomainErrors.Order.NeighborhoodRequired;
        }

        if (r.Latitude is < -90 or > 90 || r.Longitude is < -180 or > 180 || (r.Latitude is null) != (r.Longitude is null))
        {
            yield return Error.Validation("location", "Ubicación inválida.");
        }

        if (r.Guest is not null)
        {
            foreach (var e in Rules.Required(r.Guest.Name, "guest.name", 120)) { yield return e; }
            foreach (var e in Rules.Required(r.Guest.Phone, "guest.phone", 20)) { yield return e; }
            foreach (var e in Rules.Phone(r.Guest.Phone)) { yield return e; }
            if (!string.IsNullOrWhiteSpace(r.Guest.Email))
            {
                foreach (var e in Rules.Email(r.Guest.Email)) { yield return e; }
            }
        }
    }
}

internal sealed class CreateOrderHandler(
    IOrderRepository orders,
    IProductRepository products,
    ICurrentUser currentUser,
    IBusinessSettings settings,
    IPaymentSettings payments,
    IPaymentGateway gateway,
    ITrackingCodeGenerator codes,
    IUserRepository users,
    IDeliveryZone zone,
    IConsentRepository consents,
    IClock clock,
    IUnitOfWork uow) : IRequestHandler<CreateOrderCommand, CreateOrderResult>
{
    public async Task<Result<CreateOrderResult>> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        // Domicilios solo dentro de la zona de cobertura (Facatativá).
        if (request.DeliveryType == DeliveryType.Delivery &&
            !zone.Accepts(request.Address ?? string.Empty, request.Neighborhood ?? string.Empty, request.AddressReference,
                request.Latitude, request.Longitude))
        {
            return DomainErrors.Order.OutsideDeliveryZone;
        }

        if (request.PaymentMethod == PaymentMethod.Online && !payments.OnlineEnabled)
        {
            return DomainErrors.Payment.Disabled;
        }

        var ids = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var catalog = (await products.GetByIdsAsync(ids, cancellationToken)).ToDictionary(p => p.Id);
        if (catalog.Count != ids.Count)
        {
            return DomainErrors.Product.NotFound;
        }

        // Con sesión se ignoran los datos de invitado: el pedido queda en la cuenta (y suma sellos).
        var userId = currentUser.UserId;
        var guest = userId is null && request.Guest is { } g ? new GuestContact(g.Name, g.Phone, g.Email) : null;

        // Invitados: deben autorizar el tratamiento de sus datos (con cuenta ya lo hicieron al registrarse).
        if (userId is null && !request.AcceptedPolicies)
        {
            return Auth.ConsentErrors.Required;
        }

        var number = await orders.NextNumberAsync(cancellationToken);
        var created = Order.Create(userId, guest, number, codes.NewCode(), request.DeliveryType, request.PaymentMethod,
            request.Address, request.Notes, settings.DeliveryFee);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var order = created.Value;
        order.SetDeliveryLocation(request.Neighborhood ?? string.Empty, request.AddressReference, request.Latitude, request.Longitude);

        foreach (var item in request.Items)
        {
            var product = catalog[item.ProductId];
            var added = order.AddItem(product, item.Quantity);
            if (added.IsFailure)
            {
                return added.Error;
            }

            // Inventario: se descuenta al pedir (si el plato lo controla). La concurrencia optimista
            // del producto evita vender la última unidad dos veces.
            var stock = product.DecreaseStock(item.Quantity);
            if (stock.IsFailure)
            {
                return stock.Error;
            }
        }

        if (order.PaymentMethod == PaymentMethod.Online)
        {
            order.ApplyPaymentFee(PaymentFeeCalculator.Calculate(order.AmountBeforePaymentFee, payments));
        }

        orders.Add(order);
        if (guest is not null)
        {
            consents.Add(new PolicyConsent(guest.Phone, null, order.Id, "pedido", clock.UtcNow, currentUser.IpAddress));
        }

        await uow.SaveChangesAsync(cancellationToken);

        string? checkoutUrl = null;
        if (order.PaymentMethod == PaymentMethod.Online)
        {
            var email = guest?.Email ?? (userId is { } id ? (await users.GetByIdAsync(id, cancellationToken))?.Email : null);
            try
            {
                checkoutUrl = (await gateway.CreateCheckoutAsync(order, email, cancellationToken)).CheckoutUrl;
            }
            catch (HttpRequestException)
            {
                // El pedido queda creado; el cliente puede reintentar el pago desde el seguimiento.
                checkoutUrl = null;
            }
        }

        return new CreateOrderResult(order.ToDto(), checkoutUrl);
    }
}

// ---------- Mis pedidos ----------

public sealed record GetMyOrdersQuery : IQuery<IReadOnlyList<OrderDto>>;

internal sealed class GetMyOrdersHandler(IOrderRepository orders, ICurrentUser currentUser)
    : IRequestHandler<GetMyOrdersQuery, IReadOnlyList<OrderDto>>
{
    public async Task<Result<IReadOnlyList<OrderDto>>> Handle(GetMyOrdersQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        var list = await orders.GetByUserAsync(userId, cancellationToken);
        return list.Select(o => o.ToDto()).ToList();
    }
}

// ---------- Detalle (dueño o admin: evita IDOR) ----------

public sealed record GetOrderByIdQuery(Guid Id) : IQuery<OrderDto>;

internal sealed class GetOrderByIdHandler(IOrderRepository orders, ICurrentUser currentUser)
    : IRequestHandler<GetOrderByIdQuery, OrderDto>
{
    public async Task<Result<OrderDto>> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(request.Id, cancellationToken);

        // Se responde NotFound (no Forbidden) para no revelar que el pedido existe.
        if (order is null || (!currentUser.IsAdmin && (order.UserId is null || order.UserId != currentUser.UserId)))
        {
            return DomainErrors.Order.NotFound;
        }

        return order.ToDto();
    }
}

// ---------- Cancelar (cliente) ----------

public sealed record CancelMyOrderCommand(Guid Id) : ICommand<OrderDto>;

/// <summary>Devuelve al inventario lo de un pedido cancelado.</summary>
internal sealed class StockRestorer(IProductRepository products)
{
    public async Task RestoreAsync(Order order, CancellationToken ct)
    {
        var ids = order.Items.Select(i => i.ProductId).Distinct().ToList();
        var byId = (await products.GetByIdsAsync(ids, ct)).ToDictionary(p => p.Id);
        foreach (var item in order.Items)
        {
            if (byId.TryGetValue(item.ProductId, out var product))
            {
                product.IncreaseStock(item.Quantity);
            }
        }
    }
}

internal sealed class CancelMyOrderHandler(IOrderRepository orders, ICurrentUser currentUser, StockRestorer stock, IUnitOfWork uow)
    : IRequestHandler<CancelMyOrderCommand, OrderDto>
{
    public async Task<Result<OrderDto>> Handle(CancelMyOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(request.Id, cancellationToken);
        if (order is null || order.UserId is null || order.UserId != currentUser.UserId)
        {
            return DomainErrors.Order.NotFound;
        }

        var result = order.CancelByCustomer();
        if (result.IsFailure)
        {
            return result.Error;
        }

        await stock.RestoreAsync(order, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
        return order.ToDto();
    }
}

// ---------- Admin: listado y cambio de estado ----------

public sealed record SearchOrdersQuery(OrderStatus? Status, int Page = 1, int PageSize = 20) : IQuery<PagedResult<OrderDto>>;

internal sealed class SearchOrdersValidator : IValidator<SearchOrdersQuery>
{
    public IEnumerable<Error> Validate(SearchOrdersQuery r) => Rules.Paging(r.Page, r.PageSize);
}

internal sealed class SearchOrdersHandler(IOrderRepository orders)
    : IRequestHandler<SearchOrdersQuery, PagedResult<OrderDto>>
{
    public async Task<Result<PagedResult<OrderDto>>> Handle(SearchOrdersQuery request, CancellationToken cancellationToken)
    {
        var page = await orders.SearchAsync(request.Status, request.Page, request.PageSize, cancellationToken);
        return page.Map(o => o.ToDto());
    }
}

public sealed record UpdateOrderStatusCommand(Guid Id, OrderStatus Status) : ICommand<OrderDto>;

internal sealed class UpdateOrderStatusHandler(IOrderRepository orders, StockRestorer stock, Store.SaleRecorder sales, IUnitOfWork uow)
    : IRequestHandler<UpdateOrderStatusCommand, OrderDto>
{
    public async Task<Result<OrderDto>> Handle(UpdateOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(request.Id, cancellationToken);
        if (order is null)
        {
            return DomainErrors.Order.NotFound;
        }

        var result = order.ChangeStatus(request.Status);
        if (result.IsFailure)
        {
            return result.Error;
        }

        if (request.Status == OrderStatus.Cancelled)
        {
            await stock.RestoreAsync(order, cancellationToken);
        }
        else if (request.Status == OrderStatus.Delivered)
        {
            // El pedido entregado entra solo a la caja (ventas, costos e insumos).
            await sales.RecordOrderAsync(order, cancellationToken);
        }

        await uow.SaveChangesAsync(cancellationToken);
        return order.ToDto();
    }
}
