using Project.DataAccess;

namespace Project.Migrations;

public static class ApiKeyManagementMigration
{
    private const string MigrationId =
        "2026-12-11-api-key-management-v1";
    private const string PreviousProfilesMigrationId =
        "2026-12-11-api-key-profiles-v1";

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

        if (HasMigration(connection, transaction, MigrationId))
        {
            transaction.Commit();
            return;
        }

        if (!TableExists(connection, transaction, "User"))
            throw new InvalidOperationException(
                "The User table must exist before API-key management can be migrated.");
        if (!TableExists(connection, transaction, "Account"))
            throw new InvalidOperationException(
                "The Account table must exist before API-key management can be migrated.");
        if (!TableExists(connection, transaction, "UserEndpointPermissions"))
            throw new InvalidOperationException(
                "The UserEndpointPermissions table must exist before API-key management can be migrated.");

        connection.Execute("""
            CREATE TABLE IF NOT EXISTS ApiKeyProfiles (
                app_name TEXT PRIMARY KEY COLLATE NOCASE
            );

            CREATE TABLE IF NOT EXISTS ApiKeyProfilePermissions (
                app_name TEXT NOT NULL COLLATE NOCASE
                    REFERENCES ApiKeyProfiles(app_name),
                resource TEXT NOT NULL,
                action TEXT NOT NULL,
                PRIMARY KEY (app_name, resource, action)
            );
            """, transaction: transaction);

        EnsureUserStatusColumn(connection, transaction);
        MigrateLegacyUserStatus(connection, transaction);

        if (!HasMigration(
                connection,
                transaction,
                PreviousProfilesMigrationId))
        {
            ImportLegacyProfiles(connection, transaction);
        }

        GrantApiKeyManagementPermissions(connection, transaction);

        connection.Execute(
            "INSERT INTO SchemaMigrations (migration_id) VALUES (@MigrationId);",
            new { MigrationId },
            transaction);
        transaction.Commit();
    }

    private static void EnsureUserStatusColumn(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction)
    {
        var columns = connection.Query(
                "PRAGMA table_info(\"User\");",
                transaction: transaction)
            .Select(row => (string)row.name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (columns.Contains("status"))
            return;

        connection.Execute("""
            ALTER TABLE "User"
            ADD COLUMN status TEXT NOT NULL DEFAULT 'existing'
                CHECK (status IN ('existing', 'deleted'));
            """, transaction: transaction);
    }

    private static void MigrateLegacyUserStatus(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction)
    {
        if (!TableExists(connection, transaction, "UserApiKeyStatus"))
            return;

        connection.Execute("""
            UPDATE "User"
            SET status = COALESCE(
                (
                    SELECT status
                    FROM UserApiKeyStatus
                    WHERE UserApiKeyStatus.user_id = "User".user_id
                ),
                status
            );
            DROP TABLE UserApiKeyStatus;
            """, transaction: transaction);
    }

    private static void ImportLegacyProfiles(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction)
    {
        connection.Execute("""
            INSERT OR IGNORE INTO ApiKeyProfiles (app_name)
            SELECT DISTINCT app_name
            FROM User
            WHERE user_id BETWEEN 1 AND 6 OR user_id = 12;

            INSERT OR IGNORE INTO ApiKeyProfilePermissions
                (app_name, resource, action)
            SELECT u.app_name, p.resource, p.action
            FROM User u
            JOIN UserEndpointPermissions p ON p.user_id = u.user_id
            WHERE (u.user_id BETWEEN 1 AND 6 OR u.user_id = 12)
                AND p.id <= 190;

            DELETE FROM UserEndpointPermissions
            WHERE user_id BETWEEN 1 AND 6 OR user_id = 12;

            DELETE FROM UserEndpointPermissions
            WHERE id > 190;
            """, transaction: transaction);
    }

    private static void GrantApiKeyManagementPermissions(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction)
    {
        connection.Execute("""
            INSERT INTO UserEndpointPermissions (user_id, resource, action)
            SELECT u.user_id, 'api_keys', actions.action
            FROM User u
            JOIN Account a ON a.account_id = u.account_id
            CROSS JOIN (
                SELECT 'get' AS action
                UNION ALL SELECT 'post'
                UNION ALL SELECT 'delete'
            ) actions
            WHERE a.role COLLATE NOCASE = 'admin'
                AND NOT EXISTS (
                    SELECT 1
                    FROM UserEndpointPermissions p
                    WHERE p.user_id = u.user_id
                        AND p.resource = 'api_keys'
                        AND p.action = actions.action
                );
            """, transaction: transaction);
    }

    private static bool HasMigration(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string migrationId) =>
        connection.ExecuteScalar<bool>(
            """
            SELECT EXISTS(
                SELECT 1
                FROM SchemaMigrations
                WHERE migration_id = @MigrationId
            );
            """,
            new { MigrationId = migrationId },
            transaction);

    private static bool TableExists(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string tableName) =>
        connection.ExecuteScalar<bool>(
            """
            SELECT EXISTS(
                SELECT 1
                FROM sqlite_master
                WHERE type = 'table'
                    AND name = @TableName
            );
            """,
            new { TableName = tableName },
            transaction);
}
