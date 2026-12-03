using Taffy.Api.Infrastructure;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Features.Menu;
using Taffy.Application.Features.Products;

namespace Taffy.Api.Endpoints;

public sealed record AvailabilityRequest(bool IsAvailable);
public sealed record QuickEditRequest(decimal? Price, bool SetStock, int? Stock);
public sealed record AdjustPricesRequest(Guid? CategoryId, decimal Percent, decimal RoundTo);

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

        // Edición rápida desde la tabla: precio y/o inventario.
        admin.MapPatch("/{id:guid}/quick", async (Guid id, QuickEditRequest body, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new QuickEditProductCommand(id, body.Price, body.SetStock, body.Stock), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp();
        });

        admin.MapDelete("/{id:guid}", async (Guid id, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new DeleteProductCommand(id), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(_ => Results.NoContent());
        });

        admin.MapPost("/adjust-prices", async (AdjustPricesRequest body, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new AdjustPricesCommand(body.CategoryId, body.Percent, body.RoundTo), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(count => Results.Ok(new { updated = count }));
        });

        // ---------- Categorías ----------
        var cats = app.MapGroup("/api/admin/categories").WithTags("Admin · Categorías")
            .RequireAuthorization(AuthPolicies.Admin);

        cats.MapGet("/", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetCategoriesQuery(), ct)).ToHttp());

        cats.MapPost("/", async (UpsertCategoryRequest body, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new CreateCategoryCommand(body), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(c => Results.Created($"/api/admin/categories/{c.Id}", c));
        });

        cats.MapPut("/{id:guid}", async (Guid id, UpsertCategoryRequest body, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new UpdateCategoryCommand(id, body), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp();
        });

        cats.MapDelete("/{id:guid}", async (Guid id, ISender sender, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await sender.Send(new DeleteCategoryCommand(id), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(_ => Results.NoContent());
        });
    }
}
