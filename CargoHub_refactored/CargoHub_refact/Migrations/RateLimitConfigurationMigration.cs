using Project.DataAccess;

namespace Project.Migrations;

public static class RateLimitConfigurationMigration
{
    private const string MigrationId = "2026-12-08-rate-limit-configuration-v1";

    public static void Run(string? databasePath = null)
    {
        using var connection = DatabaseConnection.CreateConnection(databasePath);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        connection.Execute("""
            CREATE TABLE IF NOT EXISTS SchemaMigrations (
                migration_id TEXT PRIMARY KEY,
                applied_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            """, transaction: transaction);

        // Voer deze migratie maar een keer uit per database.
        var alreadyApplied = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM SchemaMigrations WHERE migration_id = @Id;",
            new { Id = MigrationId }, transaction);

        if (alreadyApplied > 0)
        {
            transaction.Commit();
            return;
        }

        // Een lege user_id geldt voor alle API-keys op dit endpoint.
        // Met een user_id kan een API-key een eigen configuratie krijgen.
        connection.Execute("""
            CREATE TABLE IF NOT EXISTS RateLimitConfiguration (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                method TEXT NOT NULL CHECK (method IN ('GET', 'HEAD', 'POST', 'PUT', 'DELETE', 'PATCH')),
                route TEXT NOT NULL CHECK (length(route) > 1 AND substr(route, 1, 1) = '/' AND route = trim(route) AND route = lower(route)),
                user_id INTEGER NULL REFERENCES User(user_id) ON DELETE CASCADE,
                permit_limit INTEGER NOT NULL CHECK (typeof(permit_limit) = 'integer' AND permit_limit > 0 AND permit_limit <= 2147483647),
                window_seconds INTEGER NOT NULL CHECK (typeof(window_seconds) = 'integer' AND window_seconds > 0 AND window_seconds <= 2147483647),
                segments_per_window INTEGER NOT NULL CHECK (typeof(segments_per_window) = 'integer' AND segments_per_window > 0 AND segments_per_window <= window_seconds)
            );

            CREATE UNIQUE INDEX IF NOT EXISTS UX_RateLimitConfiguration_Endpoint
                ON RateLimitConfiguration (method, route)
                WHERE user_id IS NULL;

            CREATE UNIQUE INDEX IF NOT EXISTS UX_RateLimitConfiguration_ApiKeyEndpoint
                ON RateLimitConfiguration (user_id, method, route)
                WHERE user_id IS NOT NULL;
            """, transaction: transaction);

        // Registreer de migratie pas wanneer de tabel en indexen zijn aangemaakt.
        connection.Execute(
            "INSERT INTO SchemaMigrations (migration_id) VALUES (@Id);",
            new { Id = MigrationId }, transaction);
        transaction.Commit();
    }
}
