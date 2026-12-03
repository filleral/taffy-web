using Taffy.Domain.Common;
using Taffy.Domain.Errors;

namespace Taffy.Domain.Entities;

/// <summary>Producto del menú. Los precios se manejan en pesos colombianos (COP) sin decimales.</summary>
public sealed class Product : AuditableEntity
{
    private readonly List<ProductImage> _images = [];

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

    /// <summary>Unidades disponibles. Null = sin límite (no se controla inventario).</summary>
    public int? Stock { get; private set; }

    /// <summary>Borrado lógico: el plato desaparece del menú pero los pedidos antiguos conservan su historial.</summary>
    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>Fotos subidas desde el panel (la de menor orden es la principal).</summary>
    public IReadOnlyCollection<ProductImage> Images => _images;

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

    public Result SetStock(int? stock)
    {
        if (stock is < 0 or > 100_000)
        {
            return DomainErrors.Product.InvalidStock;
        }

        Stock = stock;
        if (stock == 0)
        {
            IsAvailable = false;
        }

        return Result.Success();
    }

    /// <summary>Descuenta inventario al vender. Al llegar a 0 queda agotado automáticamente.</summary>
    public Result DecreaseStock(int quantity)
    {
        if (Stock is null)
        {
            return Result.Success();
        }

        if (Stock < quantity)
        {
            return DomainErrors.Product.OutOfStock(Name, Stock.Value);
        }

        Stock -= quantity;
        if (Stock == 0)
        {
            IsAvailable = false;
        }

        return Result.Success();
    }

    /// <summary>Devuelve inventario cuando se cancela un pedido.</summary>
    public void IncreaseStock(int quantity)
    {
        if (Stock is null || IsDeleted)
        {
            return;
        }

        var wasEmpty = Stock == 0;
        Stock += quantity;
        if (wasEmpty)
        {
            IsAvailable = true;
        }
    }

    public Result ChangePrice(decimal price)
    {
        if (price is <= 0 or > 10_000_000)
        {
            return DomainErrors.Product.InvalidPrice;
        }

        Price = price;
        return Result.Success();
    }

    /// <summary>Borrado lógico: libera el nombre para poder crear otro plato igual.</summary>
    public void Delete(DateTimeOffset now)
    {
        if (IsDeleted)
        {
            return;
        }

        IsDeleted = true;
        DeletedAt = now;
        IsAvailable = false;
        IsFeatured = false;
        Slug = $"{Slug}--eliminado-{Id.ToString("N")[..8]}";
    }

    public void Highlight(string? badge, int sortOrder)
    {
        IsFeatured = true;
        Badge = badge;
        SortOrder = sortOrder;
    }

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;
}
