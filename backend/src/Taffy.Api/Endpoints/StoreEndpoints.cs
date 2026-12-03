using Microsoft.AspNetCore.Http.Features;
using Taffy.Api.Infrastructure;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Features.Store;
using Taffy.Domain.Entities;

namespace Taffy.Api.Endpoints;

public sealed record AdjustSupplyRequest(StockMovementKind Kind, decimal Quantity, string? Note);
public sealed record SaveClosingRequest(decimal OpeningBase, decimal? CountedCash, string? Note);
public sealed record MarkShoppingRequest(bool Bought, decimal? RealPrice);
public sealed record SetRecipeRequest(IReadOnlyList<RecipeLineRequest> Items);

/// <summary>Gestión de la tienda (lo que antes era el Excel) y fotos de los platos.</summary>
internal static class StoreEndpoints
{
    private const long MaxImageRequest = ProductImage.MaxBytes + (64 * 1024);
    private const long MaxImportRequest = 8 * 1024 * 1024;

    public static void MapStoreEndpoints(this IEndpointRouteBuilder app)
    {
        MapImages(app);

        var store = app.MapGroup("/api/admin/store").WithTags("Admin · Tienda").RequireAuthorization(AuthPolicies.Admin);

        // ---------- Panel ----------
        store.MapGet("/panel", async (DateOnly? month, ISender s, CancellationToken ct) => (await s.Send(new GetStorePanelQuery(month), ct)).ToHttp());

        // ---------- Caja (ventas) ----------
        store.MapGet("/sales", async (DateOnly? date, ISender s, CancellationToken ct) => (await s.Send(new GetDaySalesQuery(date), ct)).ToHttp());
        store.MapPost("/sales", async (CreateSaleCommand body, ISender s, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await s.Send(body, ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct); // puede cambiar el inventario de los platos
            return result.ToHttp(x => Results.Created($"/api/admin/store/sales/{x.Id}", x));
        });
        store.MapPost("/sales/{id:guid}/void", async (Guid id, ISender s, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await s.Send(new VoidSaleCommand(id), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(_ => Results.NoContent());
        });

        // ---------- Compras y gastos ----------
        store.MapGet("/expenses", async (DateOnly? from, DateOnly? to, ISender s, CancellationToken ct) =>
            (await s.Send(new GetExpensesQuery(from, to), ct)).ToHttp());
        store.MapPost("/expenses", async (CreateExpenseRequest body, ISender s, CancellationToken ct) =>
            (await s.Send(new CreateExpenseCommand(body), ct)).ToHttp(x => Results.Created($"/api/admin/store/expenses/{x.Id}", x)));
        store.MapPut("/expenses/{id:guid}", async (Guid id, CreateExpenseRequest body, ISender s, CancellationToken ct) =>
            (await s.Send(new UpdateExpenseCommand(id, body), ct)).ToHttp());
        store.MapDelete("/expenses/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
            (await s.Send(new DeleteExpenseCommand(id), ct)).ToHttp(_ => Results.NoContent()));

        // ---------- Insumos ----------
        store.MapGet("/supplies", async (ISender s, CancellationToken ct) => (await s.Send(new GetSuppliesQuery(), ct)).ToHttp());
        store.MapPost("/supplies", async (UpsertSupplyRequest body, ISender s, CancellationToken ct) =>
            (await s.Send(new CreateSupplyCommand(body), ct)).ToHttp(id => Results.Created($"/api/admin/store/supplies/{id}", new { id })));
        store.MapPut("/supplies/{id:guid}", async (Guid id, UpsertSupplyRequest body, ISender s, CancellationToken ct) =>
            (await s.Send(new UpdateSupplyCommand(id, body), ct)).ToHttp(_ => Results.NoContent()));
        store.MapDelete("/supplies/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
            (await s.Send(new DeleteSupplyCommand(id), ct)).ToHttp(_ => Results.NoContent()));
        store.MapPost("/supplies/{id:guid}/adjust", async (Guid id, AdjustSupplyRequest body, ISender s, CancellationToken ct) =>
            (await s.Send(new AdjustSupplyCommand(id, body.Kind, body.Quantity, body.Note), ct)).ToHttp(_ => Results.NoContent()));
        store.MapPost("/waste", async (WasteProductCommand body, ISender s, CancellationToken ct) =>
            (await s.Send(body, ct)).ToHttp(value => Results.Ok(new { value })));
        store.MapGet("/movements", async (int? days, ISender s, CancellationToken ct) =>
            (await s.Send(new GetStockMovementsQuery(days ?? 30), ct)).ToHttp());

        // ---------- Recetas y costos ----------
        store.MapGet("/costs", async (ISender s, CancellationToken ct) => (await s.Send(new GetProductCostsQuery(), ct)).ToHttp());
        store.MapPut("/recipes/{productId:guid}", async (Guid productId, SetRecipeRequest body, ISender s, CancellationToken ct) =>
            (await s.Send(new SetRecipeCommand(productId, body.Items), ct)).ToHttp(_ => Results.NoContent()));
        store.MapPost("/recipes/{productId:guid}/apply-price", async (Guid productId, ISender s, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await s.Send(new ApplyRecommendedPriceCommand(productId), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(price => Results.Ok(new { price }));
        });

        // ---------- Fiados ----------
        store.MapGet("/credits", async (ISender s, CancellationToken ct) => (await s.Send(new GetCreditsQuery(), ct)).ToHttp());
        store.MapPost("/credits", async (AddCreditCommand body, ISender s, CancellationToken ct) =>
            (await s.Send(body, ct)).ToHttp(_ => Results.NoContent()));
        store.MapDelete("/credits/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
            (await s.Send(new DeleteCreditCommand(id), ct)).ToHttp(_ => Results.NoContent()));

        // ---------- Cierre de caja ----------
        store.MapGet("/closing", async (DateOnly? date, ISender s, CancellationToken ct) => (await s.Send(new GetClosingQuery(date), ct)).ToHttp());
        store.MapGet("/closings", async (int? days, ISender s, CancellationToken ct) =>
            (await s.Send(new GetClosingHistoryQuery(days ?? 45), ct)).ToHttp());
        store.MapPut("/closing/{date}", async (DateOnly date, SaveClosingRequest body, ISender s, CancellationToken ct) =>
            (await s.Send(new SaveClosingCommand(date, body.OpeningBase, body.CountedCash, body.Note), ct)).ToHttp());

        // ---------- Saldos ----------
        store.MapGet("/balances", async (ISender s, CancellationToken ct) => (await s.Send(new GetBalancesQuery(), ct)).ToHttp());
        store.MapPut("/balances", async (SetBalancesCommand body, ISender s, CancellationToken ct) =>
            (await s.Send(body, ct)).ToHttp(_ => Results.NoContent()));
        store.MapPost("/own-movements", async (AddOwnMovementCommand body, ISender s, CancellationToken ct) =>
            (await s.Send(body, ct)).ToHttp(_ => Results.NoContent()));
        store.MapDelete("/own-movements/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
            (await s.Send(new DeleteOwnMovementCommand(id), ct)).ToHttp(_ => Results.NoContent()));

        // ---------- Metas y gastos fijos ----------
        store.MapGet("/settings", async (ISender s, CancellationToken ct) => (await s.Send(new GetStoreSettingsQuery(), ct)).ToHttp());
        store.MapPut("/settings", async (UpdateStoreSettingsCommand body, ISender s, CancellationToken ct) =>
            (await s.Send(body, ct)).ToHttp(_ => Results.NoContent()));
        store.MapPost("/fixed-costs", async (UpsertFixedCostCommand body, ISender s, CancellationToken ct) =>
            (await s.Send(body, ct)).ToHttp(id => Results.Ok(new { id })));
        store.MapDelete("/fixed-costs/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
            (await s.Send(new DeleteFixedCostCommand(id), ct)).ToHttp(_ => Results.NoContent()));

        // ---------- Por comprar ----------
        store.MapGet("/shopping", async (ISender s, CancellationToken ct) => (await s.Send(new GetShoppingListQuery(), ct)).ToHttp());
        store.MapPost("/shopping", async (UpsertShoppingItemCommand body, ISender s, CancellationToken ct) =>
            (await s.Send(body, ct)).ToHttp(id => Results.Ok(new { id })));
        store.MapPatch("/shopping/{id:guid}", async (Guid id, MarkShoppingRequest body, ISender s, CancellationToken ct) =>
            (await s.Send(new MarkShoppingItemCommand(id, body.Bought, body.RealPrice), ct)).ToHttp(_ => Results.NoContent()));
        store.MapDelete("/shopping/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
            (await s.Send(new DeleteShoppingItemCommand(id), ct)).ToHttp(_ => Results.NoContent()));
        store.MapDelete("/shopping/bought", async (ISender s, CancellationToken ct) =>
            (await s.Send(new DeleteShoppingItemCommand(null), ct)).ToHttp(_ => Results.NoContent()));

        // ---------- Importar el Excel (una vez) ----------
        store.MapPost("/import", async (HttpRequest request, ISender s, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            AllowBody(request, MaxImportRequest);
            if (!request.HasJsonContentType())
            {
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }

            var body = await request.ReadFromJsonAsync<StoreImportRequest>(ct);
            if (body is null)
            {
                return Results.BadRequest();
            }

            var result = await s.Send(new ImportStoreDataCommand(body), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp();
        });
    }

    private static void MapImages(IEndpointRouteBuilder app)
    {
        // Público: la foto se sirve con caché larga (el id nunca cambia de contenido).
        app.MapGet("/api/images/{id:guid}", async (Guid id, HttpContext http, ISender s, CancellationToken ct) =>
        {
            var etag = $"\"{id:N}\"";
            if (http.Request.Headers.IfNoneMatch.ToString().Contains(etag, StringComparison.Ordinal))
            {
                return Results.StatusCode(StatusCodes.Status304NotModified);
            }

            var result = await s.Send(new GetImageQuery(id), ct);
            if (result.IsFailure)
            {
                return result.ToProblem();
            }

            http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            http.Response.Headers.ETag = etag;
            return Results.File(result.Value.Data, result.Value.ContentType);
        })
        .WithTags("Imágenes")
        .CacheOutput(p => p.Expire(TimeSpan.FromHours(6)).SetVaryByRouteValue("id"))
        .DisableRateLimiting();

        var images = app.MapGroup("/api/admin/products/{productId:guid}/images").WithTags("Admin · Fotos")
            .RequireAuthorization(AuthPolicies.Admin);

        images.MapPost("/", async (Guid productId, HttpRequest request, ISender s, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            AllowBody(request, MaxImageRequest);
            if (!request.HasFormContentType)
            {
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
            }

            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length is 0 or > ProductImage.MaxBytes)
            {
                return Taffy.Domain.Common.Result.Failure(StoreErrors.ImageTooBig).ToProblem();
            }

            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, ct);
            var result = await s.Send(new UploadProductImageCommand(productId, buffer.ToArray()), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(x => Results.Created($"/api/images/{x.Id}", x));
        }).DisableAntiforgery();

        images.MapDelete("/{imageId:guid}", async (Guid productId, Guid imageId, ISender s, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await s.Send(new DeleteProductImageCommand(productId, imageId), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(_ => Results.NoContent());
        });

        images.MapPost("/{imageId:guid}/main", async (Guid productId, Guid imageId, ISender s, OutputCacheInvalidator cache, CancellationToken ct) =>
        {
            var result = await s.Send(new SetMainProductImageCommand(productId, imageId), ct);
            await cache.InvalidateMenuAsync(result.IsSuccess, ct);
            return result.ToHttp(_ => Results.NoContent());
        });
    }

    /// <summary>Sube el límite de tamaño solo para esta petición (el global es 256 KB).</summary>
    private static void AllowBody(HttpRequest request, long max)
    {
        var feature = request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
        {
            feature.MaxRequestBodySize = max;
        }
    }
}
