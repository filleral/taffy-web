using Microsoft.EntityFrameworkCore;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Services;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;

namespace Taffy.Infrastructure.Persistence;

public sealed class TaffyDbContext(DbContextOptions<TaffyDbContext> options, IClock clock) : DbContext(options), IUnitOfWork
{
    public const string OrderNumberSequence = "OrderNumbers";

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductImageData> ProductImageData => Set<ProductImageData>();
    public DbSet<Supply> Supplies => Set<Supply>();
    public DbSet<RecipeItem> RecipeItems => Set<RecipeItem>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleLine> SaleLines => Set<SaleLine>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ExpenseLine> ExpenseLines => Set<ExpenseLine>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<CreditEntry> CreditEntries => Set<CreditEntry>();
    public DbSet<CashClosing> CashClosings => Set<CashClosing>();
    public DbSet<OwnMovement> OwnMovements => Set<OwnMovement>();
    public DbSet<FixedCost> FixedCosts => Set<FixedCost>();
    public DbSet<ShoppingItem> ShoppingItems => Set<ShoppingItem>();
    public DbSet<StoreSettings> StoreSettings => Set<StoreSettings>();
    public DbSet<PolicyConsent> PolicyConsents => Set<PolicyConsent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<int>(OrderNumberSequence).StartsAt(1001).IncrementsBy(1);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TaffyDbContext).Assembly);

        // Concurrencia optimista según el motor: SQL Server usa rowversion; PostgreSQL usa la columna de sistema xmin.
        var isPostgres = Database.IsNpgsql();
        foreach (var type in modelBuilder.Model.GetEntityTypes().Where(t => typeof(AuditableEntity).IsAssignableFrom(t.ClrType)).ToList())
        {
            var entity = modelBuilder.Entity(type.ClrType);
            if (isPostgres)
            {
                entity.Ignore(nameof(AuditableEntity.RowVersion));
                entity.Property<uint>("xmin").HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
            }
            else
            {
                entity.Property(nameof(AuditableEntity.RowVersion)).IsRowVersion();
            }
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Pesos colombianos: sin decimales en la práctica, pero se deja margen.
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
        configurationBuilder.Properties<string>().HaveMaxLength(256);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
