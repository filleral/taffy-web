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
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            SslMode = SslMode.Require,
        };

        return builder.ConnectionString;
    }
}
