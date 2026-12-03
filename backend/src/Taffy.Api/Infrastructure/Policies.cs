using Microsoft.AspNetCore.OutputCaching;

namespace Taffy.Api.Infrastructure;

internal static class AuthPolicies
{
    public const string Admin = "Admin";
}

internal static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string AdminAuth = "admin-auth";
    public const string Tracking = "tracking";
    public const string Orders = "orders";
}

internal static class OutputCachePolicies
{
    public const string Menu = "menu";
    public const string MenuTag = "menu";
}

/// <summary>Invalida la caché del menú cuando el admin cambia productos.</summary>
internal sealed class OutputCacheInvalidator(IOutputCacheStore store)
{
    public async Task InvalidateMenuAsync(bool changed, CancellationToken ct)
    {
        if (changed)
        {
            await store.EvictByTagAsync(OutputCachePolicies.MenuTag, ct);
        }
    }
}
