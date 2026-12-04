using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Security;
using Taffy.Application.Abstractions.Services;
using Taffy.Application.Features.Orders;
using Taffy.Infrastructure.Payments;
using Taffy.Infrastructure.Persistence;
using Taffy.Infrastructure.Persistence.Repositories;
using Taffy.Infrastructure.Persistence.Seed;
using Taffy.Infrastructure.Security;
using Taffy.Infrastructure.Services;

namespace Taffy.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Taffy")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:Taffy.");

        // Proveedor intercambiable: PostgreSQL (Neon, gratis) hoy; SQL Server (Azure SQL) después.
        var provider = DatabaseProvider.Parse(configuration["Database:Provider"]);
        services.AddDbContext<TaffyDbContext>(options =>
        {
            if (provider == DatabaseProvider.Postgres)
            {
                options.UseNpgsql(DatabaseProvider.ToNpgsqlConnectionString(connectionString), pg =>
                {
                    pg.EnableRetryOnFailure(maxRetryCount: 5);
                    pg.MigrationsAssembly(typeof(TaffyDbContext).Assembly.FullName);
                });
            }
            else
            {
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.EnableRetryOnFailure(maxRetryCount: 5); // resiliencia para Azure SQL
                    sql.MigrationsAssembly(typeof(TaffyDbContext).Assembly.FullName);
                });
            }
        });

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<TaffyDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IDashboardReadService, DashboardReadService>();
        services.AddScoped<IProductImageRepository, ProductImageRepository>();
        services.AddScoped<ISupplyRepository, SupplyRepository>();
        services.AddScoped<IStoreRepository, StoreRepository>();
        services.AddScoped<IConsentRepository, ConsentRepository>();
        services.AddScoped<DbInitializer>();

        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.Section))
            .Validate(o => o.SigningKey.Length >= 32, "Jwt:SigningKey debe tener al menos 32 caracteres.")
            .ValidateOnStart();
        services.AddOptions<BusinessOptions>().Bind(configuration.GetSection(BusinessOptions.Section));
        services.AddOptions<SeedOptions>().Bind(configuration.GetSection(SeedOptions.Section));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<BusinessSettings>();
        services.AddSingleton<IBusinessSettings>(sp => sp.GetRequiredService<BusinessSettings>());
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // ---------- Zona de domicilios (solo Facatativá) ----------
        var zone = configuration.GetSection(DeliveryZoneOptions.Section).Get<DeliveryZoneOptions>() ?? new DeliveryZoneOptions();
        services.AddSingleton<IDeliveryZone>(new DeliveryZonePolicy(
            new DeliveryZoneSettings(zone.City, zone.CenterLatitude, zone.CenterLongitude, zone.RadiusKm, zone.BlockedPlaces)));

        // ---------- Pagos (Mercado Pago) ----------
        services.AddOptions<MercadoPagoOptions>().Bind(configuration.GetSection(MercadoPagoOptions.Section));
        services.AddSingleton<IPaymentSettings, MercadoPagoSettings>();
        services.AddSingleton<ITrackingCodeGenerator, TrackingCodeGenerator>();
        services.AddSingleton<MercadoPagoSignatureValidator>();
        services.AddHttpClient<IPaymentGateway, MercadoPagoGateway>(c =>
        {
            c.BaseAddress = new Uri("https://api.mercadopago.com/");
            c.Timeout = TimeSpan.FromSeconds(15);
        });

        services.AddHealthChecks().AddDbContextCheck<TaffyDbContext>("database");

        return services;
    }
}
