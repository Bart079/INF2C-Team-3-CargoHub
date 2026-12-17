using Microsoft.Data.Sqlite;
using Project.DataAccess;

namespace Project.Migrations;

public static class FloorManagerMigration
{
    private const string MigrationId = "2026-12-16-floor-manager-v1";

    public static void Run(string? email, string? databasePath = null)
    {
        using var connection = DatabaseConnection.CreateConnection(databasePath);

        connection.Open();

        using var transaction = connection.BeginTransaction();

        try
        {
            Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS SchemaMigrations (
                migration_id TEXT PRIMARY KEY,
                applied_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            """);
            
            if (Scalar<bool>(
                connection,
                transaction,
                """
                SELECT EXISTS(
                SELECT 1 FROM SchemaMigrations
                WHERE migration_id = @MigrationId
                );
                """,
                ("@MigrationId", MigrationId)))
            {
                transaction.Commit();
                return;
            }
            
            bool managerExists = Scalar<bool>(
                connection,
                transaction,
                """
                SELECT EXISTS(
                SELECT 1 FROM  Account
                WHERE role = 'manager'
                );
                """);
            
            if (!managerExists)
            {
                if (string.IsNullOrWhiteSpace(email))
                {
                    throw new InvalidOperationException("Floor manager email is missing from the configuration.");
                }

                Execute(
                    connection, 
                    transaction,
                    """
                    INSERT INTO Account (role, naam, email)
                    VALUES ('manager', 'floormanager1', @Email);
                    """,
                    ("@Email", email));
            }

            Execute(
                connection,
                transaction,
                """
                INSERT INTO SchemaMigrations (migration_id)
                VALUES (@MigrationId);
                """,
                ("@MigrationId", MigrationId));

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
    private static bool Scalar<T>(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        params (string Name, object Value)[] parameters)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;

            foreach (var parameter in parameters)
            {
                command.Parameters.AddWithValue(parameter.Name, parameter.Value);
            }
            return Convert.ToBoolean(command.ExecuteScalar());
        }
        private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql, params (string Name, object Value)[] parameters)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;

            foreach (var parameter in parameters)
            {
                command.Parameters.AddWithValue(parameter.Name, parameter.Value);
            }
            command.ExecuteNonQuery();
        }
    }