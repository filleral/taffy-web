using Taffy.Api.Infrastructure;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Features.Auth;
using Taffy.Application.Features.Dashboard;
using Taffy.Application.Features.Orders;
using Taffy.Domain.Enums;

namespace Taffy.Api.Endpoints;

public sealed record UpdateStatusRequest(OrderStatus Status);
public sealed record UpdateUserAccessRequest(UserRole Role, bool IsActive);
public sealed record LoyaltyRequest(string Instagram);
public sealed record ReviewLoyaltyRequest(bool Approve);

internal static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        // ---------- Público: comprar con o sin cuenta, cotizar y seguir el pedido ----------
        var shop = app.MapGroup("/api/orders").WithTags("Compra");

        shop.MapPost("/", async (CreateOrderCommand body, ISender sender, CancellationToken ct) =>
            (await sender.Send(body, ct)).ToHttp(r => Results.Created($"/api/orders/track/{r.Order.TrackingCode}", r)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Orders);

        shop.MapPost("/quote", async (QuoteRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new QuoteOrderQuery(body), ct)).ToHttp())
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Tracking);

        var track = shop.MapGroup("/track/{code}").AllowAnonymous().RequireRateLimiting(RateLimitPolicies.Tracking);

        track.MapGet("/", async (string code, ISender sender, CancellationToken ct) =>
            (await sender.Send(new TrackOrderQuery(code), ct)).ToHttp());

        track.MapPost("/pay", async (string code, ISender sender, CancellationToken ct) =>
            (await sender.Send(new StartPaymentCommand(code), ct)).ToHttp());

        track.MapPost("/sync", async (string code, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SyncPaymentCommand(code), ct)).ToHttp());

        // ---------- Cliente con sesión ----------
        var orders = app.MapGroup("/api/orders").WithTags("Pedidos").RequireAuthorization();

        orders.MapGet("/mine", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyOrdersQuery(), ct)).ToHttp());

        orders.MapGet("/loyalty", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyLoyaltyQuery(), ct)).ToHttp());

        orders.MapPost("/loyalty/request", async (LoyaltyRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RequestLoyaltyCommand(body.Instagram), ct)).ToHttp(_ => Results.NoContent()));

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

        admin.MapGet("/users", async (string? term, bool? pendingLoyalty, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SearchUsersQuery(term, pendingLoyalty ?? false, page ?? 1, pageSize ?? 20), ct)).ToHttp());

        admin.MapPatch("/users/{id:guid}/loyalty", async (Guid id, ReviewLoyaltyRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ReviewLoyaltyCommand(id, body.Approve), ct)).ToHttp(_ => Results.NoContent()));

        admin.MapPatch("/users/{id:guid}", async (Guid id, UpdateUserAccessRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new UpdateUserAccessCommand(id, body.Role, body.IsActive), ct)).ToHttp(_ => Results.NoContent()));
    }
}
