using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Common;
using Taffy.Application.Features.Menu;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Products;

// Casos de uso de administración del catálogo.

public sealed record GetAllProductsQuery : IQuery<IReadOnlyList<ProductDto>>;

internal sealed class GetAllProductsHandler(IProductRepository products)
    : IRequestHandler<GetAllProductsQuery, IReadOnlyList<ProductDto>>
{
    public async Task<Result<IReadOnlyList<ProductDto>>> Handle(GetAllProductsQuery request, CancellationToken cancellationToken)
    {
        var items = await products.GetAllAsync(onlyAvailable: false, cancellationToken);
        return items.OrderBy(p => p.Category?.SortOrder).ThenBy(p => p.SortOrder).ThenBy(p => p.Name)
            .Select(p => p.ToDto()).ToList();
    }
}

public sealed record UpsertProductRequest(
    Guid CategoryId,
    string Name,
    string? Description,
    decimal Price,
    string? ImageUrl,
    bool IsFeatured,
    string? Badge,
    int SortOrder);

internal static class ProductRules
{
    public static IEnumerable<Error> Validate(UpsertProductRequest r)
    {
        foreach (var e in Rules.Required(r.Name, "name", 120)) { yield return e; }
        foreach (var e in Rules.MaxLength(r.Description, "description", 500)) { yield return e; }
        foreach (var e in Rules.MaxLength(r.Badge, "badge", 30)) { yield return e; }

        if (r.Price is <= 0 or > 10_000_000)
        {
            yield return DomainErrors.Product.InvalidPrice;
        }

        if (r.ImageUrl is not null &&
            (r.ImageUrl.Length > 500 || !Uri.TryCreate(r.ImageUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
        {
            yield return Error.Validation("imageUrl", "La imagen debe ser una URL https válida.");
        }
    }
}

// ---------- Crear ----------

public sealed record CreateProductCommand(UpsertProductRequest Data) : ICommand<ProductDto>;

internal sealed class CreateProductValidator : IValidator<CreateProductCommand>
{
    public IEnumerable<Error> Validate(CreateProductCommand r) => ProductRules.Validate(r.Data);
}

internal sealed class CreateProductHandler(IProductRepository products, ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<CreateProductCommand, ProductDto>
{
    public async Task<Result<ProductDto>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var d = request.Data;
        if (!await categories.ExistsAsync(d.CategoryId, cancellationToken))
        {
            return DomainErrors.Category.NotFound;
        }

        var slug = Slug.From(d.Name);
        if (await products.SlugExistsAsync(slug, null, cancellationToken))
        {
            return DomainErrors.Product.SlugInUse;
        }

        var created = Product.Create(d.CategoryId, d.Name, slug, d.Description, d.Price);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var product = created.Value;
        product.Update(d.CategoryId, d.Name, slug, d.Description, d.Price, d.ImageUrl, d.IsFeatured, d.Badge, d.SortOrder);
        products.Add(product);
        await uow.SaveChangesAsync(cancellationToken);
        return product.ToDto();
    }
}

// ---------- Actualizar ----------

public sealed record UpdateProductCommand(Guid Id, UpsertProductRequest Data) : ICommand<ProductDto>;

internal sealed class UpdateProductValidator : IValidator<UpdateProductCommand>
{
    public IEnumerable<Error> Validate(UpdateProductCommand r) => ProductRules.Validate(r.Data);
}

internal sealed class UpdateProductHandler(IProductRepository products, ICategoryRepository categories, IUnitOfWork uow)
    : IRequestHandler<UpdateProductCommand, ProductDto>
{
    public async Task<Result<ProductDto>> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var d = request.Data;
        var product = await products.GetByIdAsync(request.Id, cancellationToken);
        if (product is null)
        {
            return DomainErrors.Product.NotFound;
        }

        if (!await categories.ExistsAsync(d.CategoryId, cancellationToken))
        {
            return DomainErrors.Category.NotFound;
        }

        var slug = Slug.From(d.Name);
        if (await products.SlugExistsAsync(slug, product.Id, cancellationToken))
        {
            return DomainErrors.Product.SlugInUse;
        }

        var updated = product.Update(d.CategoryId, d.Name, slug, d.Description, d.Price, d.ImageUrl, d.IsFeatured, d.Badge, d.SortOrder);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await uow.SaveChangesAsync(cancellationToken);
        return product.ToDto();
    }
}

// ---------- Disponibilidad (agotado / disponible) ----------

public sealed record SetProductAvailabilityCommand(Guid Id, bool IsAvailable) : ICommand<Unit>;

internal sealed class SetProductAvailabilityHandler(IProductRepository products, IUnitOfWork uow)
    : IRequestHandler<SetProductAvailabilityCommand, Unit>
{
    public async Task<Result<Unit>> Handle(SetProductAvailabilityCommand request, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(request.Id, cancellationToken);
        if (product is null)
        {
            return DomainErrors.Product.NotFound;
        }

        product.SetAvailability(request.IsAvailable);
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
