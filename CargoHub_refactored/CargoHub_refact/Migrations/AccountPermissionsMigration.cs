using Microsoft.Data.Sqlite;
using Project.DataAccess;

namespace Project.Migrations;

public static class AccountPermissionsMigration
{
    private const string MigrationId = "2026-12-03-account-permissions-v2";
    private const string UserTable = "User";
    private const string PermissionTable = "UserEndpointPermissions";
    private const string MigratedUserTable = "User_AccountMigration";
    private const string MigratedPermissionTable =
        "UserEndpointPermissions_AccountMigration";
    private static readonly IReadOnlyDictionary<string, string> LegacyAccountNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["analytics_dashboard"] = "jan",
            ["smartglass_reader"] = "kees",
            ["order_picker"] = "bart",
            ["receiving_station"] = "tabitha",
            ["shipping_station"] = "jade",
            ["facility_management"] = "truus",
            ["Swagger"] = "swagger"
        };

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
                    "SELECT EXISTS(SELECT 1 FROM SchemaMigrations WHERE migration_id = @MigrationId);",
                    ("@MigrationId", MigrationId)))
            {
                transaction.Commit();
                return;
            }

            Execute(connection, transaction, """
                CREATE TABLE IF NOT EXISTS Account (
                    account_id INTEGER PRIMARY KEY AUTOINCREMENT,
                    role TEXT NOT NULL,
                    naam TEXT NOT NULL,
                    email TEXT NOT NULL
                );
                """);

            var userColumns = GetColumns(connection, transaction, UserTable);
            var users = ReadUsers(connection, transaction, userColumns);
            var accountIds = CreateAccountMappings(
                connection, transaction, users, userColumns.Contains("account_id"));

            var permissionColumns =
                GetColumns(connection, transaction, PermissionTable);
            var permissions =
                ReadPermissions(connection, transaction, permissionColumns);

            CreateMigratedTables(connection, transaction);
            CopyUsers(connection, transaction, users, accountIds);
            CopyPermissions(
                connection, transaction, permissions, permissionColumns, accountIds);

            if (TableExists(connection, transaction, PermissionTable))
                Execute(connection, transaction, $"DROP TABLE \"{PermissionTable}\";");
            if (TableExists(connection, transaction, UserTable))
                Execute(connection, transaction, $"DROP TABLE \"{UserTable}\";");

            Execute(
                connection,
                transaction,
                $"ALTER TABLE \"{MigratedUserTable}\" RENAME TO \"{UserTable}\";");
            Execute(
                connection,
                transaction,
                $"ALTER TABLE \"{MigratedPermissionTable}\" RENAME TO \"{PermissionTable}\";");

            EnsureNoForeignKeyViolations(connection, transaction, UserTable);
            EnsureNoForeignKeyViolations(connection, transaction, PermissionTable);

            Execute(
                connection,
                transaction,
                "INSERT INTO SchemaMigrations (migration_id) VALUES (@MigrationId);",
                ("@MigrationId", MigrationId));
            transaction.Commit();
        }
        finally
        {
            Execute(connection, null, "PRAGMA foreign_keys = ON;");
        }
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

    private static List<LegacyUser> ReadUsers(
        SqliteConnection connection,
        SqliteTransaction transaction,
        HashSet<string> columns)
    {
        if (!columns.Contains("user_id"))
            return new List<LegacyUser>();

        var accountColumn = columns.Contains("account_id")
            ? ", account_id"
            : string.Empty;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            $"SELECT user_id, api_key_hash, app_name{accountColumn} FROM \"{UserTable}\";";
        using var reader = command.ExecuteReader();
        var users = new List<LegacyUser>();
        while (reader.Read())
        {
            users.Add(new LegacyUser(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                columns.Contains("account_id") && !reader.IsDBNull(3)
                    ? reader.GetInt32(3)
                    : null));
        }

        return users;
    }

    private static Dictionary<int, int> CreateAccountMappings(
        SqliteConnection connection,
        SqliteTransaction transaction,
        List<LegacyUser> users,
        bool userHasAccountId)
    {
        var accountIds = new Dictionary<int, int>();
        foreach (var user in users)
        {
            var name = ResolveLegacyAccountName(user);
            if (userHasAccountId &&
                user.AccountId is int existingId &&
                AccountExists(connection, transaction, existingId))
            {
                Execute(
                    connection,
                    transaction,
                    """
                    UPDATE Account
                    SET role = @Role, naam = @Name, email = @Email
                    WHERE account_id = @AccountId;
                    """,
                    ("@Role", "user"),
                    ("@Name", name),
                    ("@Email", $"{name}@test.nl"),
                    ("@AccountId", existingId));
                accountIds.Add(user.UserId, existingId);
                continue;
            }

            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO Account (role, naam, email)
                VALUES (@Role, @Name, @Email);
                SELECT last_insert_rowid();
                """;
            command.Parameters.AddWithValue("@Role", "user");
            command.Parameters.AddWithValue("@Name", name);
            command.Parameters.AddWithValue("@Email", $"{name}@test.nl");
            accountIds.Add(user.UserId, Convert.ToInt32(command.ExecuteScalar()));
        }

        return accountIds;
    }

    private static string ResolveLegacyAccountName(LegacyUser user)
    {
        if (LegacyAccountNames.TryGetValue(user.AppName, out var name))
            return name;

        throw new InvalidOperationException(
            $"No account name mapping exists for legacy app '{user.AppName}' (user ID {user.UserId}); migration was rolled back.");
    }

    private static List<LegacyPermission> ReadPermissions(
        SqliteConnection connection,
        SqliteTransaction transaction,
        HashSet<string> columns)
    {
        if (columns.Count == 0)
            return new List<LegacyPermission>();

        if (!columns.Contains("id") ||
            !columns.Contains("resource") ||
            !columns.Contains("action") ||
            (!columns.Contains("user_id") && !columns.Contains("account_id")))
        {
            throw new InvalidOperationException(
                $"{PermissionTable} has an unsupported schema; migration was not applied.");
        }

        var userColumn = columns.Contains("user_id") ? ", user_id" : string.Empty;
        var accountColumn = columns.Contains("account_id") ? ", account_id" : string.Empty;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            $"SELECT id, resource, action{userColumn}{accountColumn} FROM \"{PermissionTable}\";";
        using var reader = command.ExecuteReader();
        var permissions = new List<LegacyPermission>();
        while (reader.Read())
        {
            var index = 3;
            int? userId = null;
            int? accountId = null;
            if (columns.Contains("user_id"))
            {
                userId = reader.IsDBNull(index) ? null : reader.GetInt32(index);
                index++;
            }
            if (columns.Contains("account_id"))
                accountId = reader.IsDBNull(index) ? null : reader.GetInt32(index);

            permissions.Add(new LegacyPermission(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                userId,
                accountId));
        }

        return permissions;
    }

    private static void CreateMigratedTables(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        if (TableExists(connection, transaction, MigratedUserTable) ||
            TableExists(connection, transaction, MigratedPermissionTable))
        {
            throw new InvalidOperationException(
                "Temporary migration tables already exist; inspect the database before retrying.");
        }

        Execute(connection, transaction, $"""
            CREATE TABLE "{MigratedUserTable}" (
                user_id INTEGER PRIMARY KEY AUTOINCREMENT,
                api_key_hash TEXT NOT NULL UNIQUE,
                app_name TEXT NOT NULL,
                account_id INTEGER NOT NULL REFERENCES Account(account_id)
            );
            """);
        Execute(connection, transaction, $"""
            CREATE TABLE "{MigratedPermissionTable}" (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                account_id INTEGER NOT NULL REFERENCES Account(account_id),
                resource TEXT NOT NULL,
                action TEXT NOT NULL
            );
            """);
    }

    private static void CopyUsers(
        SqliteConnection connection,
        SqliteTransaction transaction,
        List<LegacyUser> users,
        Dictionary<int, int> accountIds)
    {
        foreach (var user in users)
        {
            if (!accountIds.TryGetValue(user.UserId, out var accountId))
                throw new InvalidOperationException(
                    $"No account could be assigned to legacy user {user.UserId}.");

            Execute(
                connection,
                transaction,
                $"""
                INSERT INTO "{MigratedUserTable}"
                    (user_id, api_key_hash, app_name, account_id)
                VALUES (@UserId, @ApiKeyHash, @AppName, @AccountId);
                """,
                ("@UserId", user.UserId),
                ("@ApiKeyHash", user.ApiKeyHash),
                ("@AppName", user.AppName),
                ("@AccountId", accountId));
        }
    }

    private static void CopyPermissions(
        SqliteConnection connection,
        SqliteTransaction transaction,
        List<LegacyPermission> permissions,
        HashSet<string> columns,
        Dictionary<int, int> accountIds)
    {
        foreach (var permission in permissions)
        {
            int accountId;
            if (permission.AccountId is int existingAccountId &&
                AccountExists(connection, transaction, existingAccountId))
            {
                accountId = existingAccountId;
            }
            else if (permission.UserId is int userId &&
                     accountIds.TryGetValue(userId, out var mappedAccountId))
            {
                accountId = mappedAccountId;
            }
            else
            {
                throw new InvalidOperationException(
                    $"Permission {permission.Id} cannot be mapped to an account; migration was not applied.");
            }

            Execute(
                connection,
                transaction,
                $"""
                INSERT INTO "{MigratedPermissionTable}"
                    (id, account_id, resource, action)
                VALUES (@Id, @AccountId, @Resource, @Action);
                """,
                ("@Id", permission.Id),
                ("@AccountId", accountId),
                ("@Resource", permission.Resource),
                ("@Action", permission.Action));
        }
    }

    private static bool AccountExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int accountId) =>
        Scalar<bool>(
            connection,
            transaction,
            "SELECT EXISTS(SELECT 1 FROM Account WHERE account_id = @AccountId);",
            ("@AccountId", accountId));

    private static bool TableExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table) =>
        Scalar<bool>(
            connection,
            transaction,
            "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @Table);",
            ("@Table", table));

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

    private sealed record LegacyUser(
        int UserId,
        string ApiKeyHash,
        string AppName,
        int? AccountId);

    private sealed record LegacyPermission(
        int Id,
        string Resource,
        string Action,
        int? UserId,
        int? AccountId);
}
