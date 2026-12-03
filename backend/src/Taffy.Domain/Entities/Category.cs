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
    public IReadOnlyCollection<Product> Products => _products;

    public void Update(string name, string slug, string icon, int sortOrder)
    {
        Name = name.Trim();
        Slug = slug;
        Icon = icon;
        SortOrder = sortOrder;
    }
}
