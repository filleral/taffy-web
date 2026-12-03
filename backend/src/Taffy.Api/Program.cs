using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Taffy.Api.Endpoints;
using Taffy.Api.Infrastructure;
using Taffy.Application;
using Taffy.Application.Abstractions.Security;
using Taffy.Domain.Enums;
using Taffy.Infrastructure;
using Taffy.Infrastructure.Persistence.Seed;
using Taffy.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Render (y otros PaaS) indican el puerto en la variable PORT.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// Limita el tamaño de cualquier petición (defensa contra DoS por payloads grandes).
builder.WebHost.ConfigureKestrel(k =>
{
    k.Limits.MaxRequestBodySize = 256 * 1024;
    k.AddServerHeader = false;
});

// ---------- Capas ----------
foreach (var r in ApplicationServices.Describe())
{
    builder.Services.AddScoped(r.Service, r.Implementation);
}

builder.Services.AddInfrastructure(config);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<OutputCacheInvalidator>();
builder.Services.Configure<AuthCookieOptions>(config.GetSection(AuthCookieOptions.Section));

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.MaxDepth = 16;

    // Anti "mass assignment": si alguien envía campos que no existen (p. ej. "role": "Admin"
    // al registrarse), la petición se rechaza en vez de ignorarse en silencio.
    o.SerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow;
});

// ---------- Errores ----------
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
{
    ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
    ctx.ProblemDetails.Extensions.Remove("exception");
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---------- Autenticación y autorización ----------
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
    {
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Value.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Value.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.Value.GetKey(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimNames.Name,
            RoleClaimType = ClaimNames.Role,
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.Admin, p => p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.Admin)));

// ---------- Rate limiting por IP ----------
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    static string Key(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(Key(ctx), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 300,
            Window = TimeSpan.FromMinutes(1),
        }));

    // Login/registro: frena fuerza bruta y credential stuffing.
    o.AddPolicy(RateLimitPolicies.Auth, ctx => RateLimitPartition.GetSlidingWindowLimiter(Key(ctx), _ =>
        new SlidingWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6 }));

    // Acceso de administración: aún más estricto.
    o.AddPolicy(RateLimitPolicies.AdminAuth, ctx => RateLimitPartition.GetSlidingWindowLimiter(Key(ctx), _ =>
        new SlidingWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(5), SegmentsPerWindow = 5 }));

    o.AddPolicy(RateLimitPolicies.Tracking, ctx => RateLimitPartition.GetFixedWindowLimiter(Key(ctx), _ =>
        new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));

    o.AddPolicy(RateLimitPolicies.Orders, ctx => RateLimitPartition.GetFixedWindowLimiter(Key(ctx), _ =>
        new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5) }));
});

// ---------- CORS (solo orígenes configurados) ----------
var allowedOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(allowedOrigins)
    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
    .WithHeaders("Content-Type", "Authorization", AuthEndpoints.CsrfHeader)
    .AllowCredentials()
    .SetPreflightMaxAge(TimeSpan.FromHours(1))));

// ---------- Rendimiento ----------
builder.Services.AddOutputCache(o => o.AddPolicy(OutputCachePolicies.Menu, p =>
    p.Expire(TimeSpan.FromMinutes(5)).Tag(OutputCachePolicies.MenuTag)));
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);

// Detrás de Azure App Service / Front Door: respeta X-Forwarded-For/Proto.
// Solo se activa por configuración: sin proxy, un atacante podría falsificar su IP y evadir el rate limiting.
var behindProxy = config.GetValue("ReverseProxy:Enabled", false);
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

builder.Services.AddOpenApi();

var app = builder.Build();

// ---------- Pipeline ----------
if (behindProxy)
{
    app.UseForwardedHeaders();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseResponseCompression();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseOutputCache();

app.MapHealthChecks("/health").DisableRateLimiting();
app.MapAuthEndpoints();
app.MapCatalogEndpoints();
app.MapOrderEndpoints();
app.MapPaymentEndpoints();
app.MapStoreEndpoints();

// ---------- Base de datos (migraciones + menú + admin inicial) ----------
if (config.GetValue("Database:InitializeOnStartup", true))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DbInitializer>().InitializeAsync();
}

await app.RunAsync();

/// <summary>Expuesto para pruebas de integración (WebApplicationFactory).</summary>
public partial class Program;
