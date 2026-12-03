using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;

namespace Taffy.Infrastructure.Persistence.Configurations;

internal static class AuditableConfig
{
    public static void ConfigureAudit<T>(this EntityTypeBuilder<T> b) where T : AuditableEntity
    {
        // Los Id se generan en el dominio (Guid v7): EF no debe tratarlos como generados por la BD.
        b.Property(x => x.Id).ValueGeneratedNever();
        // La concurrencia (RowVersion o xmin) se configura en TaffyDbContext según el motor.
    }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users");
        b.ConfigureAudit();
        b.Property(x => x.FullName).HasMaxLength(120).IsRequired();
        b.Property(x => x.Email).HasMaxLength(254).IsRequired();
        b.HasIndex(x => x.Email).IsUnique();
        b.Property(x => x.Phone).HasMaxLength(20);
        b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        b.Property(x => x.SecurityStamp).HasMaxLength(64).IsRequired();
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.InstagramHandle).HasMaxLength(30);
        b.Property(x => x.LoyaltyStatus).HasConversion<string>().HasMaxLength(24);
        b.HasIndex(x => x.LoyaltyStatus);

        b.HasMany(x => x.RefreshTokens).WithOne().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.RefreshTokens).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("RefreshTokens");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.Property(x => x.FamilyId).HasMaxLength(32).IsRequired();
        b.Property(x => x.ReplacedByHash).HasMaxLength(64);
        b.Property(x => x.RevokedReason).HasMaxLength(60);
        b.Property(x => x.CreatedByIp).HasMaxLength(45);
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("Categories");
        b.ConfigureAudit();
        b.Property(x => x.Name).HasMaxLength(80).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(120).IsRequired();
        b.HasIndex(x => x.Slug).IsUnique();
        b.Property(x => x.Icon).HasMaxLength(30);
        b.HasMany(x => x.Products).WithOne(p => p.Category).HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Products).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("Products");
        b.ConfigureAudit();
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(140).IsRequired();
        b.HasIndex(x => x.Slug).IsUnique();
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.ImageUrl).HasMaxLength(500);
        b.Property(x => x.Badge).HasMaxLength(30);
        b.HasIndex(x => new { x.CategoryId, x.IsAvailable });
        b.HasIndex(x => x.IsDeleted);

        b.HasMany(x => x.Images).WithOne().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Images).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("Orders");
        b.ConfigureAudit();
        b.HasIndex(x => x.Number).IsUnique();
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.DeliveryType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PaymentStatus).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PaymentReference).HasMaxLength(64);
        b.Property(x => x.TrackingCode).HasMaxLength(32).IsRequired();
        b.HasIndex(x => x.TrackingCode).IsUnique();
        b.Property(x => x.GuestName).HasMaxLength(120);
        b.Property(x => x.GuestPhone).HasMaxLength(20);
        b.Property(x => x.GuestEmail).HasMaxLength(254);
        b.Ignore(x => x.IsGuest);
        b.Ignore(x => x.AwaitingOnlinePayment);
        b.Ignore(x => x.AmountBeforePaymentFee);
        b.Property(x => x.Address).HasMaxLength(250);
        b.Property(x => x.Neighborhood).HasMaxLength(80);
        b.Property(x => x.AddressReference).HasMaxLength(200);
        b.Property(x => x.Notes).HasMaxLength(500);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Items).WithOne().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.ToTable("OrderItems");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ProductName).HasMaxLength(120).IsRequired();
        b.Ignore(x => x.LineTotal);
        b.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
