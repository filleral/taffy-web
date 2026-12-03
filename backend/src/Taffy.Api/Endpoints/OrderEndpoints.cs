using Taffy.Api.Infrastructure;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Features.Auth;
using Taffy.Application.Features.Dashboard;
using Taffy.Application.Features.Orders;
using Taffy.Domain.Enums;

namespace Taffy.Api.Endpoints;

public sealed record UpdateStatusRequest(OrderStatus Status);
public sealed record UpdateUserAccessRequest(UserRole Role, bool IsActive);

internal static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/api/orders").WithTags("Pedidos").RequireAuthorization();

        orders.MapPost("/", async (CreateOrderCommand body, ISender sender, CancellationToken ct) =>
            (await sender.Send(body, ct)).ToHttp(o => Results.Created($"/api/orders/{o.Id}", o)))
            .RequireRateLimiting(RateLimitPolicies.Orders);

        orders.MapGet("/mine", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyOrdersQuery(), ct)).ToHttp());

        orders.MapGet("/loyalty", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyLoyaltyQuery(), ct)).ToHttp());

        orders.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetOrderByIdQuery(id), ct)).ToHttp());

        orders.MapPost("/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CancelMyOrderCommand(id), ct)).ToHttp());

        // ---------- Admin ----------
        var admin = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization(AuthPolicies.Admin);

        admin.MapGet("/orders", async (OrderStatus? status, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SearchOrdersQuery(status, page ?? 1, pageSize ?? 20), ct)).ToHttp());

        admin.MapPatch("/orders/{id:guid}/status", async (Guid id, UpdateStatusRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new UpdateOrderStatusCommand(id, body.Status), ct)).ToHttp());

        admin.MapGet("/dashboard", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetDashboardQuery(), ct)).ToHttp());

        admin.MapGet("/users", async (string? term, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SearchUsersQuery(term, page ?? 1, pageSize ?? 20), ct)).ToHttp());

        admin.MapPatch("/users/{id:guid}", async (Guid id, UpdateUserAccessRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new UpdateUserAccessCommand(id, body.Role, body.IsActive), ct)).ToHttp(_ => Results.NoContent()));
    }
}
