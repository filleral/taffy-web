using Taffy.Domain.Common;

namespace Taffy.Domain.Entities;

public sealed class Category : AuditableEntity
{
    private readonly List<Product> _products = [];

    private Category() { } // EF Core

    public Category(string name, string slug, string icon, int sortOrder)
    {
        Name = name.Trim();
        Slug = slug;
        Icon = icon;
        SortOrder = sortOrder;
    }

    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string Icon { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }

    /// <summary>Borrado lógico: los platos eliminados (y sus pedidos) siguen apuntando a la categoría.</summary>
    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public IReadOnlyCollection<Product> Products => _products;

    public void Delete(DateTimeOffset now)
    {
        if (IsDeleted)
        {
            return;
        }

        IsDeleted = true;
        DeletedAt = now;
        Slug = $"{Slug}--eliminada-{Id.ToString("N")[..8]}";
    }

    public void Update(string name, string slug, string icon, int sortOrder)
    {
        Name = name.Trim();
        Slug = slug;
        Icon = icon;
        SortOrder = sortOrder;
    }
}
