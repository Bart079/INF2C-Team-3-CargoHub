using Project.DataAccess;

namespace Project.Migrations;

public static class ApiKeyCreationPermissionsMigration
{
    private const string MigrationId =
        "2026-12-09-api-key-creation-permissions-v1";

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

        if (connection.ExecuteScalar<bool>(
                "SELECT EXISTS(SELECT 1 FROM SchemaMigrations WHERE migration_id = @MigrationId);",
                new { MigrationId },
                transaction))
        {
            transaction.Commit();
            return;
        }

        connection.Execute("""
            INSERT INTO UserEndpointPermissions (user_id, resource, action)
            SELECT u.user_id, 'api_keys', 'post'
            FROM User u
            JOIN Account a ON a.account_id = u.account_id
            WHERE a.role COLLATE NOCASE = 'admin'
                AND NOT EXISTS (
                    SELECT 1
                    FROM UserEndpointPermissions p
                    WHERE p.user_id = u.user_id
                        AND p.resource = 'api_keys'
                        AND p.action = 'post'
                );
            """, transaction: transaction);

        connection.Execute(
            "INSERT INTO SchemaMigrations (migration_id) VALUES (@MigrationId);",
            new { MigrationId },
            transaction);
        transaction.Commit();
    }
}
