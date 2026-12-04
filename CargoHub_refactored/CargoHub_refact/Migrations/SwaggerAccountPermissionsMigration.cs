using Microsoft.Data.Sqlite;
using Project.DataAccess;

namespace Project.Migrations;

public static class SwaggerAccountPermissionsMigration
{
    private const string MigrationId =
        "2026-12-03-swagger-account-permissions-v1";
    private static readonly string[] Actions =
        ["get", "post", "put", "delete"];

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

        if (Scalar<bool>(
                connection,
                transaction,
                "SELECT EXISTS(SELECT 1 FROM SchemaMigrations WHERE migration_id = @Id);",
                ("@Id", MigrationId)))
        {
            transaction.Commit();
            return;
        }

        var userIds = GetSwaggerUserIds(connection, transaction);
        if (userIds.Count == 0)
        {
            throw new InvalidOperationException(
                "No Swagger API key was found; account permissions were not granted.");
        }

        foreach (var userId in userIds)
        foreach (var action in Actions)
        {
            Execute(
                connection,
                transaction,
                """
                INSERT INTO UserEndpointPermissions (user_id, resource, action)
                SELECT @UserId, 'accounts', @Action
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM UserEndpointPermissions
                    WHERE user_id = @UserId
                        AND resource = 'accounts'
                        AND action = @Action
                );
                """,
                ("@UserId", userId),
                ("@Action", action));
        }

        Execute(
            connection,
            transaction,
            "INSERT INTO SchemaMigrations (migration_id) VALUES (@Id);",
            ("@Id", MigrationId));
        transaction.Commit();
    }

    private static List<int> GetSwaggerUserIds(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT user_id
            FROM User
            WHERE app_name = @AppName COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("@AppName", "Swagger");

        using var reader = command.ExecuteReader();
        var userIds = new List<int>();
        while (reader.Read())
            userIds.Add(reader.GetInt32(0));
        return userIds;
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
        SqliteTransaction transaction,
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
}
