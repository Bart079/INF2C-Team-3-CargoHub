
using Project.DataAccess;

namespace Project.Migrations;

public static class NotificationSettingsMigration
{
    private const string MigrationId = "2026-12-18-notification-settings-v1";

    public static void Run(string? databasePath = null)
    {
        using var connection = DatabaseConnection.CreateConnection(databasePath);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS SchemaMigrations (
                migration_id TEXT PRIMARY KEY,
                applied_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            """, transaction: transaction);

        var alreadyApplied = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM SchemaMigrations WHERE migration_id = @Id;", new { Id = MigrationId }, transaction);
        if (alreadyApplied == 0)
        {
            connection.Execute(
                """
                CREATE TABLE IF NOT EXISTS NotificationSettings (
                    setting_id INTEGER PRIMARY KEY CHECK (setting_id = 1),
                    notification_manager_id INTEGER NULL,
                    FOREIGN KEY (notification_manager_id)
                        REFERENCES Account(account_id)
                        ON DELETE SET NULL
                );

                INSERT OR IGNORE INTO NotificationSettings
                    (setting_id, notification_manager_id)
                VALUES (1, NULL);
                """, transaction: transaction);

            connection.Execute("INSERT INTO SchemaMigrations (migration_id) VALUES (@Id);", new { Id = MigrationId }, transaction);
        }
        connection.Execute("""
            UPDATE NotificationSettings
            SET notification_manager_id = (
                SELECT account_id
                FROM Account
                WHERE LOWER(role) = 'manager'
                AND naam = 'floormanager1'
                LIMIT 1
            )
            WHERE setting_id = 1
            AND notification_manager_id IS NULL
            AND EXISTS (
                SELECT 1
                FROM Account
                WHERE LOWER(role) = 'manager'
                    AND naam = 'floormanager1'
            );
            """, transaction: transaction);
            
        transaction.Commit();
    }
}
