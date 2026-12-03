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
    string Status,
    string DeliveryType,
    string PaymentMethod,
    string? Address,
    string? Notes,
    decimal Subtotal,
    decimal DeliveryFee,
    decimal Total,
    DateTimeOffset CreatedAt,
    string? CustomerName,
    string? CustomerPhone,
    IReadOnlyList<OrderItemDto> Items);

internal static class OrderMapping
{
    public static OrderDto ToDto(this Order o) => new(
        o.Id, o.Number, o.Status.ToString(), o.DeliveryType.ToString(), o.PaymentMethod.ToString(),
        o.Address, o.Notes, o.Subtotal, o.DeliveryFee, o.Total, o.CreatedAt,
        o.User?.FullName, o.User?.Phone,
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.UnitPrice, i.Quantity, i.LineTotal)).ToList());
}

// ---------- Crear pedido ----------

public sealed record CreateOrderItem(Guid ProductId, int Quantity);

public sealed record CreateOrderCommand(
    IReadOnlyList<CreateOrderItem> Items,
    DeliveryType DeliveryType,
    PaymentMethod PaymentMethod,
    string? Address,
    string? Notes) : ICommand<OrderDto>;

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
    }
}

internal sealed class CreateOrderHandler(
    IOrderRepository orders,
    IProductRepository products,
    ICurrentUser currentUser,
    IBusinessSettings settings,
    IUnitOfWork uow) : IRequestHandler<CreateOrderCommand, OrderDto>
{
    public async Task<Result<OrderDto>> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        var ids = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var catalog = (await products.GetByIdsAsync(ids, cancellationToken)).ToDictionary(p => p.Id);
        if (catalog.Count != ids.Count)
        {
            return DomainErrors.Product.NotFound;
        }

        var number = await orders.NextNumberAsync(cancellationToken);
        var created = Order.Create(userId, number, request.DeliveryType, request.PaymentMethod,
            request.Address, request.Notes, settings.DeliveryFee);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var order = created.Value;
        foreach (var item in request.Items)
        {
            var added = order.AddItem(catalog[item.ProductId], item.Quantity);
            if (added.IsFailure)
            {
                return added.Error;
            }
        }

        orders.Add(order);
        await uow.SaveChangesAsync(cancellationToken);
        return order.ToDto();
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
        if (order is null || (!currentUser.IsAdmin && order.UserId != currentUser.UserId))
        {
            return DomainErrors.Order.NotFound;
        }

        return order.ToDto();
    }
}

// ---------- Cancelar (cliente) ----------

public sealed record CancelMyOrderCommand(Guid Id) : ICommand<OrderDto>;

internal sealed class CancelMyOrderHandler(IOrderRepository orders, ICurrentUser currentUser, IUnitOfWork uow)
    : IRequestHandler<CancelMyOrderCommand, OrderDto>
{
    public async Task<Result<OrderDto>> Handle(CancelMyOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(request.Id, cancellationToken);
        if (order is null || order.UserId != currentUser.UserId)
        {
            return DomainErrors.Order.NotFound;
        }

        var result = order.CancelByCustomer();
        if (result.IsFailure)
        {
            return result.Error;
        }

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

internal sealed class UpdateOrderStatusHandler(IOrderRepository orders, IUnitOfWork uow)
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

        await uow.SaveChangesAsync(cancellationToken);
        return order.ToDto();
    }
}
