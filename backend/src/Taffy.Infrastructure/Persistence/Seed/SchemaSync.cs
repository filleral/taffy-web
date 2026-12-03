using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Taffy.Infrastructure.Persistence.Seed;

/// <summary>
/// Evolución aditiva del esquema sin migraciones (mientras el proyecto usa EnsureCreated):
/// ejecuta el script de creación de EF de forma idempotente, así una base ya publicada recibe
/// las tablas e índices NUEVOS sin tocar los datos. Regla del proyecto: nunca agregar columnas
/// a tablas existentes; las funcionalidades nuevas van en tablas nuevas.
/// Solo PostgreSQL (Neon). En SQL Server/Azure se usarán migraciones de EF.
/// </summary>
internal static partial class SchemaSync
{
    [GeneratedRegex(@";\s*(?:\r?\n|$)")]
    private static partial Regex StatementEnd();

    [GeneratedRegex(@"^CREATE (UNIQUE INDEX|INDEX|TABLE|SEQUENCE) (?!IF NOT EXISTS)", RegexOptions.IgnoreCase)]
    private static partial Regex CreateWithoutGuard();

    public static async Task ApplyAsync(TaffyDbContext db, ILogger logger, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql())
        {
            return;
        }

        var statements = StatementEnd().Split(db.Database.GenerateCreateScript())
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Select(s => CreateWithoutGuard().Replace(s, m => $"CREATE {m.Groups[1].Value} IF NOT EXISTS "))
            .ToList();

        var connection = db.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened)
        {
            await connection.OpenAsync(ct);
        }

        var applied = 0;
        try
        {
            foreach (var sql in statements)
            {
                await using var command = connection.CreateCommand();
                command.CommandText = sql;
                try
                {
                    await command.ExecuteNonQueryAsync(ct);
                    applied++;
                }
                catch (DbException ex)
                {
                    // Restricciones que ya existen, etc.: no es un error para una sincronización aditiva.
                    logger.LogDebug(ex, "SchemaSync omitió una instrucción.");
                }
            }
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }

        logger.LogInformation("SchemaSync: {Applied}/{Total} instrucciones verificadas.", applied, statements.Count);
    }
}
