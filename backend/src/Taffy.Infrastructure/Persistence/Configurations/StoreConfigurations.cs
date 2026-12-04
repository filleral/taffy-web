using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Taffy.Domain.Entities;

namespace Taffy.Infrastructure.Persistence.Configurations;

// Tablas de la gestión de la tienda. Todas son NUEVAS: nunca se agregan columnas a tablas existentes,
// así SchemaSync puede crearlas en una base ya publicada sin migraciones.

internal sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> b)
    {
        b.ToTable("ProductImages");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ContentType).HasMaxLength(20).IsRequired();
        b.HasIndex(x => new { x.ProductId, x.SortOrder });
    }
}

internal sealed class ProductImageDataConfiguration : IEntityTypeConfiguration<ProductImageData>
{
    public void Configure(EntityTypeBuilder<ProductImageData> b)
    {
        b.ToTable("ProductImageData");
        b.HasKey(x => x.ImageId);
        b.Property(x => x.ImageId).ValueGeneratedNever();
        b.Property(x => x.Data).IsRequired();
        b.HasOne<ProductImage>().WithOne().HasForeignKey<ProductImageData>(x => x.ImageId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SupplyConfiguration : IEntityTypeConfiguration<Supply>
{
    public void Configure(EntityTypeBuilder<Supply> b)
    {
        b.ToTable("Supplies");
        b.ConfigureAudit();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Unit).HasMaxLength(20).IsRequired();
        b.Property(x => x.Stock).HasPrecision(18, 3);
        b.Property(x => x.MinStock).HasPrecision(18, 3);
        b.Property(x => x.PackSize).HasPrecision(18, 3);
        b.HasIndex(x => x.IsDeleted);
    }
}

internal sealed class RecipeItemConfiguration : IEntityTypeConfiguration<RecipeItem>
{
    public void Configure(EntityTypeBuilder<RecipeItem> b)
    {
        b.ToTable("RecipeItems");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Quantity).HasPrecision(18, 3);
        b.HasIndex(x => new { x.ProductId, x.SupplyId }).IsUnique();
        b.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Supply).WithMany().HasForeignKey(x => x.SupplyId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> b)
    {
        b.ToTable("Sales");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Payment).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CustomerNote).HasMaxLength(120);
        b.HasIndex(x => x.At);
        b.HasIndex(x => x.OrderId).IsUnique();
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.SaleId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class SaleLineConfiguration : IEntityTypeConfiguration<SaleLine>
{
    public void Configure(EntityTypeBuilder<SaleLine> b)
    {
        b.ToTable("SaleLines");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ProductName).HasMaxLength(120).IsRequired();
        b.Property(x => x.Category).HasMaxLength(60).IsRequired();
        b.HasIndex(x => x.ProductId);
    }
}

internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> b)
    {
        b.ToTable("Expenses");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Supplier).HasMaxLength(120);
        b.Property(x => x.Invoice).HasMaxLength(60);
        b.Property(x => x.Note).HasMaxLength(200);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PaidWith).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.At);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.ExpenseId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ExpenseLineConfiguration : IEntityTypeConfiguration<ExpenseLine>
{
    public void Configure(EntityTypeBuilder<ExpenseLine> b)
    {
        b.ToTable("ExpenseLines");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Description).HasMaxLength(120).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(18, 3);
        b.HasOne<Supply>().WithMany().HasForeignKey(x => x.SupplyId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> b)
    {
        b.ToTable("StockMovements");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Quantity).HasPrecision(18, 3);
        b.Property(x => x.Note).HasMaxLength(200);
        b.HasIndex(x => x.At);
        b.HasOne(x => x.Supply).WithMany().HasForeignKey(x => x.SupplyId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CreditEntryConfiguration : IEntityTypeConfiguration<CreditEntry>
{
    public void Configure(EntityTypeBuilder<CreditEntry> b)
    {
        b.ToTable("CreditEntries");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Customer).HasMaxLength(80).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(200);
        b.HasIndex(x => x.Customer);
        b.HasIndex(x => x.SaleId);
    }
}

internal sealed class CashClosingConfiguration : IEntityTypeConfiguration<CashClosing>
{
    public void Configure(EntityTypeBuilder<CashClosing> b)
    {
        b.ToTable("CashClosings");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => x.Date).IsUnique();
        b.Property(x => x.Note).HasMaxLength(200);
    }
}

internal sealed class OwnMovementConfiguration : IEntityTypeConfiguration<OwnMovement>
{
    public void Configure(EntityTypeBuilder<OwnMovement> b)
    {
        b.ToTable("OwnMovements");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.From).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.To).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(200);
        b.HasIndex(x => x.At);
    }
}

internal sealed class FixedCostConfiguration : IEntityTypeConfiguration<FixedCost>
{
    public void Configure(EntityTypeBuilder<FixedCost> b)
    {
        b.ToTable("FixedCosts");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Concept).HasMaxLength(80).IsRequired();
    }
}

internal sealed class ShoppingItemConfiguration : IEntityTypeConfiguration<ShoppingItem>
{
    public void Configure(EntityTypeBuilder<ShoppingItem> b)
    {
        b.ToTable("ShoppingItems");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Purpose).HasMaxLength(120);
        b.Property(x => x.QuantityText).HasMaxLength(40);
        b.Property(x => x.Note).HasMaxLength(200);
    }
}

internal sealed class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> b)
    {
        b.ToTable("StoreSettings");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.RestDay).HasConversion<int>();
    }
}

internal sealed class PolicyConsentConfiguration : IEntityTypeConfiguration<PolicyConsent>
{
    public void Configure(EntityTypeBuilder<PolicyConsent> b)
    {
        b.ToTable("PolicyConsents");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Subject).HasMaxLength(254).IsRequired();
        b.Property(x => x.Channel).HasMaxLength(20).IsRequired();
        b.Property(x => x.PolicyVersion).HasMaxLength(20).IsRequired();
        b.Property(x => x.IpAddress).HasMaxLength(45);
        b.HasIndex(x => x.Subject);
        b.HasIndex(x => x.UserId);
    }
}
