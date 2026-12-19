using Microsoft.Data.Sqlite;
using Project.DataAccess;

namespace Project.Migrations;

public static class NotificationAndRowStatusMigration
{
    private const string MigrationId =
        "2026-12-09-notification-And-Row-Status-v1";
    public static void Run(string? databasePath = null)
    {
        using var connection = DatabaseConnection.CreateConnection(databasePath);
        connection.Open();

        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS SchemaMigrations (
                migration_id TEXT PRIMARY KEY,
                applied_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            """);

        if (TableExists(connection, transaction, "Notification") &&
            !ColumnExists(connection, transaction, "Notification", "is_deleted"))
        {
            Execute(connection, transaction, """
                ALTER TABLE Notification
                ADD COLUMN is_deleted INTEGER NOT NULL DEFAULT 0;
                """);
        }

        if (Scalar<bool>(
                connection,
                transaction,
                "SELECT EXISTS(SELECT 1 FROM SchemaMigrations WHERE migration_id = @Id);",
                ("@Id", MigrationId)))
        {
            transaction.Commit();
            return;
        }
        //check of de table bestaat
        if (!TableExists(connection, transaction, "Shipment") ||
        !TableExists(connection, transaction, "Order") ||
        !TableExists(connection, transaction, "Transfer"))
        {
            throw new InvalidOperationException(
                "Cannot apply NotificationAndRowStatusMigration: required tables are missing.");
        }

        //notfication tabel
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS Notification (
            notification_id INTEGER PRIMARY KEY AUTOINCREMENT,
            itemtype TEXT NOT NULL,
            item_id INTEGER NOT NULL,
            detected_at DATETIME NOT NULL,
            blockage_duration INTEGER NOT NULL,
            item_status TEXT NOT NULL,
            is_sent INTEGER NOT NULL DEFAULT 0,
            is_resolved INTEGER NOT NULL DEFAULT 0,
            is_deleted INTEGER NOT NULL DEFAULT 0
            );
            """);

        //extra rij voor status_updated_at bij shipment order en transfer eerst check if exist!
        if (!ColumnExists(connection, transaction, "Shipment", "status_updated_at"))
        {
            Execute(connection, transaction, """
                ALTER TABLE Shipment
                ADD COLUMN status_updated_at DATETIME;
                """);
        }
        Execute(connection, transaction, """
            UPDATE Shipment
            SET status_updated_at = updated_at
            WHERE status_updated_at IS NULL;
            """);

        if (!ColumnExists(connection, transaction, "Order", "status_updated_at"))
        {
            Execute(connection, transaction, """
                ALTER TABLE "Order"
                ADD COLUMN status_updated_at DATETIME;
                """);
        }
        Execute(connection, transaction, """
            UPDATE "Order"
            SET status_updated_at = updated_at
            WHERE status_updated_at IS NULL;
            """);

        if (!ColumnExists(connection, transaction, "Transfer", "status_updated_at"))
        {
            Execute(connection, transaction, """
                ALTER TABLE Transfer
                ADD COLUMN status_updated_at DATETIME;
                """);
        }
        Execute(connection, transaction, """
            UPDATE Transfer
            SET status_updated_at = updated_at
            WHERE status_updated_at IS NULL;
            """);

        Execute(
            connection,
            transaction,
            "INSERT INTO SchemaMigrations (migration_id) VALUES (@Id);",("@Id", MigrationId));
        transaction.Commit();
    }
    private static T Scalar<T>(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var parameter in parameters)
            command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        return (T)Convert.ChangeType(command.ExecuteScalar()!, typeof(T));
    }
    private static void Execute(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var parameter in parameters)
            command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        command.ExecuteNonQuery();
    }

        private static bool ColumnExists(SqliteConnection connection, SqliteTransaction transaction, string tableName, string columnName)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"PRAGMA table_info(\"{tableName}\");";

            using var reader = command.ExecuteReader();

            while (reader.Read())
            {
                if (reader["name"].ToString() == columnName)
                    return true;
            }

            return false;
        }

        private static bool TableExists(SqliteConnection connection, SqliteTransaction transaction, string tableName)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT EXISTS (
                SELECT 1
                FROM sqlite_master
                WHERE type = 'table'
                AND name = @TableName
            );
            """;

        command.Parameters.AddWithValue("@TableName", tableName);

        return Convert.ToInt32(command.ExecuteScalar()) == 1;
    }

}
