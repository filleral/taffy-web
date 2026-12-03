using Npgsql;

namespace Taffy.Infrastructure.Persistence;

/// <summary>Motor de base de datos configurado en Database:Provider ("Postgres" o "SqlServer").</summary>
public static class DatabaseProvider
{
    public const string Postgres = "Postgres";
    public const string SqlServer = "SqlServer";

    public static string Parse(string? value) =>
        string.Equals(value, Postgres, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(value, "PostgreSQL", StringComparison.OrdinalIgnoreCase)
            ? Postgres
            : SqlServer;

    /// <summary>
    /// Neon entrega la conexión como URL (postgresql://usuario:clave@host/db?sslmode=require).
    /// Npgsql necesita el formato clave=valor; esta función acepta ambos.
    /// </summary>
    public static string ToNpgsqlConnectionString(string value)
    {
        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        var uri = new Uri(value);
        var userInfo = uri.UserInfo.Split(':', 2);
        var query = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .ToDictionary(p => Uri.UnescapeDataString(p[0]).ToUpperInvariant(), p => p.Length > 1 ? Uri.UnescapeDataString(p[1]) : string.Empty);

        // Respeta ?sslmode= de la URL (Neon trae "require"). Sin parámetro: Prefer.
        var sslMode = query.TryGetValue("SSLMODE", out var mode) && Enum.TryParse<SslMode>(mode.Replace("-", string.Empty, StringComparison.Ordinal), ignoreCase: true, out var parsed)
            ? parsed
            : SslMode.Prefer;
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            SslMode = sslMode,
        };

        return builder.ConnectionString;
    }
}
