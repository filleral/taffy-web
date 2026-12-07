using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Taffy.Application.Abstractions.Security;
using Taffy.Application.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Enums;

namespace Taffy.Infrastructure.Persistence.Seed;

public sealed class SeedOptions
{
    public const string Section = "Seed";

    /// <summary>Admin inicial. Configurar con user-secrets o variables de entorno (Seed__AdminEmail, Seed__AdminPassword).</summary>
    public string? AdminEmail { get; init; }
    public string? AdminPassword { get; init; }
    public string AdminName { get; init; } = "Administrador Taffy";

    /// <summary>
    /// true = al arrancar, si el admin ya existe, le pone la contraseña de AdminPassword, lo deja como Admin,
    /// lo desbloquea y cierra sus sesiones. Úsalo una vez (Seed__ResetAdminPassword) y luego quítalo.
    /// </summary>
    public bool ResetAdminPassword { get; init; }
}

public sealed class DbInitializer(
    TaffyDbContext db,
    IPasswordHasher hasher,
    IOptions<SeedOptions> seedOptions,
    ILogger<DbInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (db.Database.GetMigrations().Any())
        {
            await db.Database.MigrateAsync(ct);
        }
        else
        {
            logger.LogWarning("No hay migraciones: se usa EnsureCreated. Crea la migración inicial antes de producción (ver README).");
            var created = await db.Database.EnsureCreatedAsync(ct);
            if (!created)
            {
                // La base ya existía (p. ej. Neon en producción): crea solo las tablas nuevas.
                await SchemaSync.ApplyAsync(db, logger, ct);
            }
        }

        await SeedMenuAsync(ct);
        await SeedAdminAsync(ct);
    }

    private async Task SeedMenuAsync(CancellationToken ct)
    {
        if (await db.Categories.AnyAsync(ct))
        {
            return;
        }

        var categoryOrder = 0;
        foreach (var seedCategory in MenuSeed.Categories)
        {
            var category = new Category(seedCategory.Name, Slug.From(seedCategory.Name), seedCategory.Icon, ++categoryOrder);
            db.Categories.Add(category);

            var productOrder = 0;
            foreach (var p in seedCategory.Products)
            {
                var product = Product.Create(category.Id, p.Name, Slug.From(p.Name), p.Description, p.Price).Value;
                product.SetSortOrder(++productOrder);
                if (p.Featured || p.Badge is not null)
                {
                    product.Update(category.Id, p.Name, Slug.From(p.Name), p.Description, p.Price, null, p.Featured, p.Badge, productOrder);
                }

                db.Products.Add(product);
            }
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Menú inicial cargado: {Count} categorías.", MenuSeed.Categories.Count);
    }

    private async Task SeedAdminAsync(CancellationToken ct)
    {
        var options = seedOptions.Value;
        if (string.IsNullOrWhiteSpace(options.AdminEmail) || string.IsNullOrWhiteSpace(options.AdminPassword))
        {
            logger.LogInformation("Seed:AdminEmail / Seed:AdminPassword no configurados: no se crea admin inicial.");
            return;
        }

        var passwordErrors = Rules.Password(options.AdminPassword, options.AdminEmail).ToList();
        if (passwordErrors.Count > 0)
        {
            throw new InvalidOperationException($"Seed:AdminPassword no cumple la política: {passwordErrors[0].Message}");
        }

        var email = User.NormalizeEmail(options.AdminEmail);
        var existing = await db.Users.Include(u => u.RefreshTokens).FirstOrDefaultAsync(u => u.Email == email, ct);
        if (existing is not null)
        {
            if (!options.ResetAdminPassword)
            {
                logger.LogInformation(
                    "El admin {Email} ya existe: su contraseña NO se cambia. Para restablecerla usa Seed__ResetAdminPassword=true.", email);
                return;
            }

            var now = DateTimeOffset.UtcNow;
            existing.ChangePassword(hasher.Hash(options.AdminPassword));
            existing.ChangeRole(UserRole.Admin);
            existing.Activate();
            existing.RegisterSuccessfulLogin(now); // limpia intentos fallidos y bloqueo
            existing.RevokeAllTokens(now, "admin-password-reset");
            await db.SaveChangesAsync(ct);
            logger.LogWarning("Contraseña del admin {Email} restablecida desde la configuración. Quita Seed__ResetAdminPassword.", email);
            return;
        }

        db.Users.Add(new User(options.AdminName, email, null, hasher.Hash(options.AdminPassword), UserRole.Admin));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Administrador inicial creado.");
    }
}
