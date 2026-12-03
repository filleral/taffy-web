namespace Taffy.Api.Infrastructure;

/// <summary>Cabeceras de seguridad recomendadas por OWASP para una API JSON.</summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var h = context.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "no-referrer";
            h["Cross-Origin-Opener-Policy"] = "same-origin";
            // Las fotos de los platos se muestran desde el frontend (otro dominio): deben poder incrustarse.
            h["Cross-Origin-Resource-Policy"] = context.Request.Path.StartsWithSegments("/api/images") ? "cross-origin" : "same-site";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            h.Remove("Server");
            h.Remove("X-Powered-By");

            if (context.Request.Path.StartsWithSegments("/api/auth"))
            {
                h["Cache-Control"] = "no-store";
            }

            return Task.CompletedTask;
        });

        return next(context);
    }
}
