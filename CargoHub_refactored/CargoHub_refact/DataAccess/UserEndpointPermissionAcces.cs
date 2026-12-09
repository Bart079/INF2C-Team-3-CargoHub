namespace Project.DataAccess;

using Dapper;

public static class UserEndpointPermissionAcces
{
    private const string _Table = "UserEndpointPermissions";

    public static void CreateTable(string? path = null)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id INTEGER NOT NULL REFERENCES User(user_id),
                resource TEXT NOT NULL,
                action TEXT NOT NULL
            );";

        using (var connection = DatabaseConnection.CreateConnection(path))
        {
            connection.Open();
            connection.Execute(sql);
        }
    }

    public static void DropTable(string? path = null)
    {
        string sql = $"DROP TABLE IF EXISTS {_Table}";
        using (var connection = DatabaseConnection.CreateConnection(path))
        {
            connection.Open();
            connection.Execute(sql);
            connection.Execute("VACUUM;");
        }
    }

    public static void ResetDatabase(string? path = null)
    {
        DropTable(path);
        CreateTable(path);
    }

    public static async Task Grant(
        int userId,
        string resource,
        string action,
        string? path = null)
    {
        if (string.IsNullOrWhiteSpace(resource))
            throw new ArgumentException("A resource is required.", nameof(resource));
        if (string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("An action is required.", nameof(action));

        const string sql = $@"
            INSERT INTO {_Table} (user_id, resource, action)
            VALUES (@UserId, @Resource, @Action);";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        await connection.ExecuteAsync(sql, new { UserId = userId, Resource = resource, Action = action });
    }

    public static async Task<bool> HasPermission(
        int userId,
        string resource,
        string action,
        string? path = null)
    {
        const string sql = $@"
            SELECT EXISTS(
                SELECT 1
                FROM {_Table}
                WHERE user_id = @UserId
                    AND resource = @Resource
                    AND action = @Action
            );";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QuerySingleAsync<bool>(
            sql, new { UserId = userId, Resource = resource, Action = action });
    }
    // Voeg alleen ontbrekende rechten toe voor de expliciet aangewezen Swagger-admin-key.
    public static async Task<int> GrantMissingSwaggerPermissions(
        int userId, IReadOnlyList<EndpointPermission> permissions, string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        using var transaction = connection.BeginTransaction();
        var allowed = await connection.QuerySingleAsync<bool>("""
            SELECT EXISTS (SELECT 1 FROM User u JOIN Account a ON a.account_id = u.account_id
                WHERE u.user_id = @UserId AND u.app_name = 'Swagger' COLLATE NOCASE
                    AND a.role = 'admin' COLLATE NOCASE);
            """, new { UserId = userId }, transaction);
        if (!allowed)
            throw new InvalidOperationException("Configured Swagger key is not a Swagger admin API key.");

        const string sql = """
            INSERT INTO UserEndpointPermissions (user_id, resource, action)
            SELECT @UserId, @Resource, @Action
            WHERE NOT EXISTS (SELECT 1 FROM UserEndpointPermissions
                WHERE user_id = @UserId AND resource = @Resource AND action = @Action);
            """;
        var added = 0;
        foreach (var permission in permissions)
            added += await connection.ExecuteAsync(sql, new { UserId = userId,
                permission.Resource, permission.Action }, transaction);
        transaction.Commit();
        return added;
    }
}
