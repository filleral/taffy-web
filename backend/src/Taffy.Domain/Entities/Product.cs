using Taffy.Domain.Common;
using Taffy.Domain.Errors;

namespace Taffy.Domain.Entities;

/// <summary>Producto del menú. Los precios se manejan en pesos colombianos (COP) sin decimales.</summary>
public sealed class Product : AuditableEntity
{
    private Product() { } // EF Core

    private Product(Guid categoryId, string name, string slug, string? description, decimal price)
    {
        CategoryId = categoryId;
        Name = name;
        Slug = slug;
        Description = description;
        Price = price;
        IsAvailable = true;
    }

    public Guid CategoryId { get; private set; }
    public Category? Category { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public decimal Price { get; private set; }
    public string? ImageUrl { get; private set; }
    public bool IsAvailable { get; private set; }
    public bool IsFeatured { get; private set; }
    public string? Badge { get; private set; }
    public int SortOrder { get; private set; }

    public static Result<Product> Create(Guid categoryId, string name, string slug, string? description, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return DomainErrors.Product.NameRequired;
        }

        if (price <= 0)
        {
            return DomainErrors.Product.InvalidPrice;
        }

        return new Product(categoryId, name.Trim(), slug, description?.Trim(), price);
    }

    public Result Update(Guid categoryId, string name, string slug, string? description, decimal price, string? imageUrl,
        bool isFeatured, string? badge, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return DomainErrors.Product.NameRequired;
        }

        if (price <= 0)
        {
            return DomainErrors.Product.InvalidPrice;
        }

        CategoryId = categoryId;
        Name = name.Trim();
        Slug = slug;
        Description = description?.Trim();
        Price = price;
        ImageUrl = imageUrl;
        IsFeatured = isFeatured;
        Badge = string.IsNullOrWhiteSpace(badge) ? null : badge.Trim();
        SortOrder = sortOrder;
        return Result.Success();
    }

    public void SetAvailability(bool isAvailable) => IsAvailable = isAvailable;

    public void Highlight(string? badge, int sortOrder)
    {
        IsFeatured = true;
        Badge = badge;
        SortOrder = sortOrder;
    }

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;
}
