using Taffy.Api.Infrastructure;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Features.Menu;
using Taffy.Application.Features.Products;

namespace Taffy.Api.Endpoints;

public sealed record AvailabilityRequest(bool IsAvailable);

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        // Público: menú (cacheable).
        var menu = app.MapGroup("/api/menu").WithTags("Menú");

        menu.MapGet("/", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMenuQuery(), ct)).ToHttp())
            .CacheOutput(OutputCachePolicies.Menu);

        menu.MapGet("/categories", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetCategoriesQuery(), ct)).ToHttp())
            .CacheOutput(OutputCachePolicies.Menu);

        // Admin: gestión del catálogo.
        var admin = app.MapGroup("/api/admin/products").WithTags("Admin · Productos")
            .RequireAuthorization(AuthPolicies.Admin);

        admin.MapGet("/", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetAllProductsQuery(), ct)).ToHttp());

        admin.MapPost("/", async (UpsertProductRequest body, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new CreateProductCommand(body), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(p => Results.Created($"/api/admin/products/{p.Id}", p));
        });

        admin.MapPut("/{id:guid}", async (Guid id, UpsertProductRequest body, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new UpdateProductCommand(id, body), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp();
        });

        admin.MapPatch("/{id:guid}/availability", async (Guid id, AvailabilityRequest body, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new SetProductAvailabilityCommand(id, body.IsAvailable), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(_ => Results.NoContent());
        });
    }
}
