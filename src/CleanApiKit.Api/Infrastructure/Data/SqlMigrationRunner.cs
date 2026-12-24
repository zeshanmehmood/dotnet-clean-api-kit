using System.Data;
using System.Reflection;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CleanApiKit.Api.Infrastructure.Data;

public sealed class SqlMigrationRunner(
    IDbConnectionFactory connectionFactory,
    ILogger<SqlMigrationRunner> logger)
{
    private static readonly Regex MigrationNamePattern = new(
        @"\.Migrations\.(?<name>\d{3}_[\w-]+\.sql)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();
        await EnsureMigrationsTableAsync(connection);

        var applied = (await connection.QueryAsync<string>(
            "SELECT id FROM _schema_migrations ORDER BY id")).ToHashSet(StringComparer.Ordinal);

        foreach (var migration in DiscoverMigrations())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (applied.Contains(migration.Id))
            {
                logger.LogDebug("Skipping already applied migration {MigrationId}", migration.Id);
                continue;
            }

            logger.LogInformation("Applying migration {MigrationId}", migration.Id);

            if (connection is SqliteConnection sqlite)
            {
                await using var transaction = await sqlite.BeginTransactionAsync(cancellationToken);
                try
                {
                    await sqlite.ExecuteAsync(new CommandDefinition(
                        migration.Sql,
                        transaction: transaction,
                        cancellationToken: cancellationToken));

                    await sqlite.ExecuteAsync(new CommandDefinition(
                        "INSERT INTO _schema_migrations (id, applied_at) VALUES (@Id, @AppliedAt)",
                        new { Id = migration.Id, AppliedAt = DateTimeOffset.UtcNow.ToString("O") },
                        transaction: transaction,
                        cancellationToken: cancellationToken));

                    await transaction.CommitAsync(cancellationToken);
                }
                catch
                {
                    await transaction.RollbackAsync(cancellationToken);
                    throw;
                }
            }
            else
            {
                using var transaction = connection.BeginTransaction();
                try
                {
                    await connection.ExecuteAsync(migration.Sql, transaction: transaction);
                    await connection.ExecuteAsync(
                        "INSERT INTO _schema_migrations (id, applied_at) VALUES (@Id, @AppliedAt)",
                        new { Id = migration.Id, AppliedAt = DateTimeOffset.UtcNow.ToString("O") },
                        transaction: transaction);
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }

            logger.LogInformation("Applied migration {MigrationId}", migration.Id);
        }
    }

    private static async Task EnsureMigrationsTableAsync(IDbConnection connection)
    {
        await connection.ExecuteAsync(
            """
            CREATE TABLE IF NOT EXISTS _schema_migrations (
                id TEXT NOT NULL PRIMARY KEY,
                applied_at TEXT NOT NULL
            );
            """);
    }

    private static IReadOnlyList<MigrationScript> DiscoverMigrations()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var migrations = new List<MigrationScript>();

        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            var match = MigrationNamePattern.Match(resourceName);
            if (!match.Success)
            {
                continue;
            }

            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Unable to read embedded migration '{resourceName}'.");
            using var reader = new StreamReader(stream);
            var sql = reader.ReadToEnd();

            migrations.Add(new MigrationScript(match.Groups["name"].Value, sql));
        }

        return migrations.OrderBy(m => m.Id, StringComparer.Ordinal).ToList();
    }

    private sealed record MigrationScript(string Id, string Sql);
}
