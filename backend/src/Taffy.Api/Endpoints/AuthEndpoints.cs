using Microsoft.Extensions.Options;
using Taffy.Api.Infrastructure;
using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Features.Auth;
using Taffy.Domain.Enums;

namespace Taffy.Api.Endpoints;

public sealed class AuthCookieOptions
{
    public const string Section = "AuthCookie";

    public string Name { get; init; } = "taffy_rt";

    /// <summary>Strict si front y API comparten sitio (recomendado). None solo si están en dominios distintos.</summary>
    public SameSiteMode SameSite { get; init; } = SameSiteMode.Strict;

    /// <summary>
    /// Cookie particionada (CHIPS). Necesaria cuando la web y la API están en dominios distintos
    /// (Firebase + Render), porque los navegadores bloquean cookies de terceros sin partición.
    /// </summary>
    public bool Partitioned { get; init; }
}

/// <summary>Respuesta pública: el refresh token NUNCA viaja en el cuerpo, solo en cookie HttpOnly.</summary>
public sealed record SessionResponse(string AccessToken, DateTimeOffset ExpiresAt, UserDto User);

public sealed record RegisterRequest(string FullName, string Email, string? Phone, string Password, bool AcceptedPolicies = false);
public sealed record LoginRequest(string Email, string Password);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

internal static class AuthEndpoints
{
    /// <summary>Cabecera anti-CSRF: obliga a un preflight CORS en las rutas que usan la cookie.</summary>
    public const string CsrfHeader = "X-Taffy-Client";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth").RequireRateLimiting(RateLimitPolicies.Auth);

        group.MapPost("/register", async (RegisterRequest body, ISender sender, HttpContext http, IOptions<AuthCookieOptions> cookie, CancellationToken ct) =>
        {
            var result = await sender.Send(new RegisterCommand(body.FullName, body.Email, body.Phone, body.Password, body.AcceptedPolicies), ct);
            return result.ToHttp(r => Session(http, cookie.Value, r, created: true));
        });

        // Dos accesos separados: clientes y administración.
        group.MapPost("/login", async (LoginRequest body, ISender sender, HttpContext http, IOptions<AuthCookieOptions> cookie, CancellationToken ct) =>
        {
            var result = await sender.Send(new LoginCommand(body.Email, body.Password, LoginPortal.Customer), ct);
            return result.ToHttp(r => Session(http, cookie.Value, r));
        });

        app.MapPost("/api/auth/admin/login", async (LoginRequest body, ISender sender, HttpContext http, IOptions<AuthCookieOptions> cookie, CancellationToken ct) =>
        {
            var result = await sender.Send(new LoginCommand(body.Email, body.Password, LoginPortal.Admin), ct);
            return result.ToHttp(r => Session(http, cookie.Value, r));
        }).WithTags("Auth").RequireRateLimiting(RateLimitPolicies.AdminAuth);

        group.MapPost("/refresh", async (ISender sender, HttpContext http, IOptions<AuthCookieOptions> cookie, CancellationToken ct) =>
        {
            if (!http.Request.Headers.ContainsKey(CsrfHeader))
            {
                return Results.BadRequest();
            }

            var raw = http.Request.Cookies[cookie.Value.Name] ?? string.Empty;
            var result = await sender.Send(new RefreshCommand(raw), ct);
            if (result.IsFailure)
            {
                ClearCookie(http, cookie.Value);
            }

            return result.ToHttp(r => Session(http, cookie.Value, r));
        });

        group.MapPost("/logout", async (ISender sender, HttpContext http, IOptions<AuthCookieOptions> cookie, CancellationToken ct) =>
        {
            if (!http.Request.Headers.ContainsKey(CsrfHeader))
            {
                return Results.BadRequest();
            }

            await sender.Send(new LogoutCommand(http.Request.Cookies[cookie.Value.Name]), ct);
            ClearCookie(http, cookie.Value);
            return Results.NoContent();
        });

        group.MapGet("/me", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMeQuery(), ct)).ToHttp())
            .RequireAuthorization();

        group.MapPost("/change-password", async (ChangePasswordRequest body, ISender sender, HttpContext http, IOptions<AuthCookieOptions> cookie, CancellationToken ct) =>
        {
            var result = await sender.Send(new ChangePasswordCommand(body.CurrentPassword, body.NewPassword), ct);
            if (result.IsSuccess)
            {
                ClearCookie(http, cookie.Value);
            }

            return result.ToHttp(_ => Results.NoContent());
        }).RequireAuthorization();
    }

    private static IResult Session(HttpContext http, AuthCookieOptions options, AuthResult r, bool created = false)
    {
        var cookie = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = options.SameSite,
            Path = "/api/auth",
            Expires = r.RefreshTokenExpiresAt,
            IsEssential = true,
        };
        if (options.Partitioned)
        {
            cookie.Extensions.Add("Partitioned");
        }

        http.Response.Cookies.Append(options.Name, r.RefreshToken, cookie);

        var body = new SessionResponse(r.AccessToken, r.AccessTokenExpiresAt, r.User);
        return created ? Results.Created("/api/auth/me", body) : Results.Ok(body);
    }

    private static void ClearCookie(HttpContext http, AuthCookieOptions options)
    {
        var cookie = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = options.SameSite,
            Path = "/api/auth",
        };
        if (options.Partitioned)
        {
            cookie.Extensions.Add("Partitioned");
        }

        http.Response.Cookies.Delete(options.Name, cookie);
    }
}
