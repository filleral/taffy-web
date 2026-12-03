using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;

namespace Taffy.Application.Features.Menu;

public sealed record ProductDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string Name,
    string Slug,
    string? Description,
    decimal Price,
    string? ImageUrl,
    bool IsAvailable,
    bool IsFeatured,
    string? Badge,
    int SortOrder,
    int? Stock,
    IReadOnlyList<Guid>? Images = null);

public sealed record CategoryDto(Guid Id, string Name, string Slug, string Icon, int SortOrder, int ProductCount = 0);

public sealed record MenuCategoryDto(Guid Id, string Name, string Slug, string Icon, IReadOnlyList<ProductDto> Products);

public sealed record MenuDto(IReadOnlyList<ProductDto> Featured, IReadOnlyList<MenuCategoryDto> Categories);

public static class ProductMapping
{
    public static ProductDto ToDto(this Product p) => new(
        p.Id, p.CategoryId, p.Category?.Name ?? string.Empty, p.Name, p.Slug, p.Description, p.Price,
        p.ImageUrl, p.IsAvailable, p.IsFeatured, p.Badge, p.SortOrder, p.Stock,
        p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAt).Select(i => i.Id).ToList());

    public static CategoryDto ToDto(this Category c) => new(c.Id, c.Name, c.Slug, c.Icon, c.SortOrder);
}

// ---------- Menú público ----------

public sealed record GetMenuQuery : IQuery<MenuDto>;

internal sealed class GetMenuHandler(ICategoryRepository categories, IProductRepository products)
    : IRequestHandler<GetMenuQuery, MenuDto>
{
    public async Task<Result<MenuDto>> Handle(GetMenuQuery request, CancellationToken cancellationToken)
    {
        var cats = await categories.GetAllAsync(cancellationToken);
        var items = await products.GetAllAsync(onlyAvailable: true, cancellationToken);

        var byCategory = items.ToLookup(p => p.CategoryId);
        var menu = cats
            .OrderBy(c => c.SortOrder)
            .Select(c => new MenuCategoryDto(c.Id, c.Name, c.Slug, c.Icon,
                byCategory[c.Id].OrderBy(p => p.SortOrder).ThenBy(p => p.Price).Select(p => p.ToDto()).ToList()))
            .Where(c => c.Products.Count > 0)
            .ToList();

        var featured = items.Where(p => p.IsFeatured).OrderBy(p => p.SortOrder).Select(p => p.ToDto()).ToList();
        return new MenuDto(featured, menu);
    }
}

public sealed record GetCategoriesQuery : IQuery<IReadOnlyList<CategoryDto>>;

internal sealed class GetCategoriesHandler(ICategoryRepository categories)
    : IRequestHandler<GetCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    public async Task<Result<IReadOnlyList<CategoryDto>>> Handle(GetCategoriesQuery request, CancellationToken cancellationToken)
    {
        var cats = await categories.GetAllAsync(cancellationToken);
        var counts = await categories.CountProductsAsync(cancellationToken);
        return cats.OrderBy(c => c.SortOrder)
            .Select(c => c.ToDto() with { ProductCount = counts.TryGetValue(c.Id, out var n) ? n : 0 })
            .ToList();
    }
}
