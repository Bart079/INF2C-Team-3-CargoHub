using Microsoft.Data.Sqlite;
using Project.DataAccess;

namespace Project.Migrations;

public static class ApiKeyEndpointPermissionsMigration
{
    private const string MigrationId =
        "2026-12-03-api-key-endpoint-permissions-v1";
    private const string PermissionTable = "UserEndpointPermissions";
    private const string MigratedPermissionTable =
        "UserEndpointPermissions_ApiKeyMigration";

    public static void Run(string? databasePath = null)
    {
        using var connection = DatabaseConnection.CreateConnection(databasePath);
        connection.Open();
        Execute(connection, null, "PRAGMA foreign_keys = OFF;");

        try
        {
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

            var columns = GetColumns(connection, transaction, PermissionTable);
            if (!columns.Contains("account_id") &&
                !columns.Contains("user_id"))
            {
                CreatePermissionTable(
                    connection, transaction, PermissionTable);
            }
            else if (columns.Contains("account_id") &&
                     !columns.Contains("user_id"))
            {
                MigrateAccountPermissions(connection, transaction);
            }
            else if (columns.Contains("account_id") &&
                     columns.Contains("user_id"))
            {
                throw new InvalidOperationException(
                    $"{PermissionTable} has both account_id and user_id; inspect the schema before migrating.");
            }

            EnsureNoForeignKeyViolations(
                connection, transaction, PermissionTable);
            Execute(
                connection,
                transaction,
                "INSERT INTO SchemaMigrations (migration_id) VALUES (@Id);",
                ("@Id", MigrationId));
            transaction.Commit();
        }
        finally
        {
            Execute(connection, null, "PRAGMA foreign_keys = ON;");
        }
    }

    private static void MigrateAccountPermissions(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        var users = ReadUsers(connection, transaction);
        var permissions = ReadPermissions(connection, transaction);

        if (TableExists(connection, transaction, MigratedPermissionTable))
        {
            throw new InvalidOperationException(
                $"Temporary table {MigratedPermissionTable} already exists; inspect the database before retrying.");
        }

        CreatePermissionTable(connection, transaction, MigratedPermissionTable);
        foreach (var permission in permissions)
        {
            var matchingUsers = users
                .Where(user => user.AccountId == permission.AccountId)
                .ToList();
            if (matchingUsers.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Permission {permission.Id} refers to account {permission.AccountId}, which has no API keys; migration was rolled back.");
            }

            foreach (var user in matchingUsers)
            {
                Execute(
                    connection,
                    transaction,
                    $"""
                    INSERT INTO "{MigratedPermissionTable}"
                        (user_id, resource, action)
                    VALUES (@UserId, @Resource, @Action);
                    """,
                    ("@UserId", user.UserId),
                    ("@Resource", permission.Resource),
                    ("@Action", permission.Action));
            }
        }

        Execute(
            connection,
            transaction,
            $"DROP TABLE \"{PermissionTable}\";");
        Execute(
            connection,
            transaction,
            $"ALTER TABLE \"{MigratedPermissionTable}\" RENAME TO \"{PermissionTable}\";");
    }

    private static List<ApiKeyUser> ReadUsers(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        if (!TableExists(connection, transaction, "User"))
        {
            throw new InvalidOperationException(
                "User table is missing; API-key permissions cannot be migrated.");
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT user_id, account_id FROM \"User\";";
        using var reader = command.ExecuteReader();
        var users = new List<ApiKeyUser>();
        while (reader.Read())
            users.Add(new ApiKeyUser(reader.GetInt32(0), reader.GetInt32(1)));
        return users;
    }

    private static List<AccountPermission> ReadPermissions(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            SELECT id, account_id, resource, action
            FROM "{PermissionTable}";
            """;
        using var reader = command.ExecuteReader();
        var permissions = new List<AccountPermission>();
        while (reader.Read())
        {
            permissions.Add(new AccountPermission(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetString(3)));
        }

        return permissions;
    }

    private static HashSet<string> GetColumns(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table)
    {
        if (!TableExists(connection, transaction, table))
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"PRAGMA table_info(\"{table}\");";
        using var reader = command.ExecuteReader();
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            columns.Add(reader.GetString(1));
        return columns;
    }

    private static void CreatePermissionTable(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table) =>
        Execute(connection, transaction, $"""
            CREATE TABLE "{table}" (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL REFERENCES User(user_id),
                resource TEXT NOT NULL,
                action TEXT NOT NULL
            );
            """);

    private static bool TableExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table) =>
        Scalar<bool>(
            connection,
            transaction,
            "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @Table);",
            ("@Table", table));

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

    private static void EnsureNoForeignKeyViolations(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"PRAGMA foreign_key_check(\"{table}\");";
        using var reader = command.ExecuteReader();
        if (reader.Read())
        {
            throw new InvalidOperationException(
                $"Foreign-key violations were found in {table}; migration was rolled back.");
        }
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

    private sealed record ApiKeyUser(int UserId, int AccountId);

    private sealed record AccountPermission(
        int Id,
        int AccountId,
        string Resource,
        string Action);
}
