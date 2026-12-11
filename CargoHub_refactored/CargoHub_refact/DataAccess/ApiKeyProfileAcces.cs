using Dapper;

namespace Project.DataAccess;

public static class ApiKeyProfileAcces
{
    public static void CreateTable(string? path = null)
    {
        const string sql = """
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
            """;

        using var connection = DatabaseConnection.CreateConnection(path);
        connection.Open();
        connection.Execute(sql);
    }

    public static async Task<IReadOnlyList<ApiKeyProfileModel>> GetAll()
    {
        const string sql = """
            SELECT
                profiles.app_name AS AppName,
                permissions.resource AS Resource,
                permissions.action AS Action
            FROM ApiKeyProfiles profiles
            LEFT JOIN ApiKeyProfilePermissions permissions
                ON permissions.app_name = profiles.app_name COLLATE NOCASE
            ORDER BY profiles.app_name, permissions.resource, permissions.action;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var profiles = new List<ApiKeyProfileModel>();
        var profilesByName = new Dictionary<
            string,
            (ApiKeyProfileModel Profile, List<CreateApiKeyPermissionResponseModel> Permissions)>(
                StringComparer.OrdinalIgnoreCase);

        await connection.QueryAsync<
            ApiKeyProfileModel,
            ProfilePermissionRow,
            ApiKeyProfileModel>(
            sql,
            (profile, permission) =>
            {
                if (!profilesByName.TryGetValue(profile.AppName, out var entry))
                {
                    entry = (profile, new List<CreateApiKeyPermissionResponseModel>());
                    profilesByName.Add(profile.AppName, entry);
                    profiles.Add(profile);
                }

                if (permission?.Resource is not null && permission.Action is not null)
                {
                    entry.Permissions.Add(
                        new CreateApiKeyPermissionResponseModel(
                            permission.Resource,
                            permission.Action));
                }

                return entry.Profile;
            },
            splitOn: "Resource");

        foreach (var profile in profiles)
        {
            profile.Permissions = profilesByName[profile.AppName].Permissions;
        }

        return profiles;
    }

    public static async Task<ApiKeyProfileModel?> GetByName(string appName)
    {
        const string sql = """
            SELECT app_name AS AppName
            FROM ApiKeyProfiles
            WHERE app_name = @AppName COLLATE NOCASE;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var profile = await connection.QuerySingleOrDefaultAsync<ApiKeyProfileModel>(
            sql,
            new { AppName = appName });
        if (profile is null)
            return null;

        profile.Permissions = await GetPermissions(connection, profile.AppName);
        return profile;
    }

    public static async Task<bool> HasEffectivePermission(
        int userId,
        string resource,
        string action,
        string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QuerySingleAsync<bool>(
            """
            SELECT EXISTS(
                SELECT 1
                FROM UserEndpointPermissions
                WHERE user_id = @UserId
                    AND resource = @Resource
                    AND action = @Action
                UNION ALL
                SELECT 1
                FROM User u
                JOIN ApiKeyProfilePermissions p
                    ON p.app_name = u.app_name COLLATE NOCASE
                WHERE u.user_id = @UserId
                    AND u.status = 'existing'
                    AND p.resource = @Resource
                    AND p.action = @Action
            );
            """,
            new { UserId = userId, Resource = resource, Action = action });
    }

    public static async Task<bool> Create(
        string appName,
        string resource,
        string action)
    {
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        var inserted = await connection.ExecuteAsync(
            """
            INSERT INTO ApiKeyProfiles (app_name)
            VALUES (@AppName)
            ON CONFLICT(app_name) DO NOTHING;
            """,
            new { AppName = appName },
            transaction);
        if (inserted == 0)
        {
            await transaction.RollbackAsync();
            return false;
        }

        await connection.ExecuteAsync(
            """
            INSERT INTO ApiKeyProfilePermissions (app_name, resource, action)
            VALUES (@AppName, @Resource, @Action);
            """,
            new { AppName = appName, Resource = resource, Action = action },
            transaction);
        await transaction.CommitAsync();
        return true;
    }

    public static async Task<ApiKeyProfileModel?> AddPermission(
        string appName,
        string resource,
        string action)
    {
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        var profileExists = await connection.ExecuteScalarAsync<bool>(
            """
            SELECT EXISTS(
                SELECT 1
                FROM ApiKeyProfiles
                WHERE app_name = @AppName COLLATE NOCASE
            );
            """,
            new { AppName = appName },
            transaction);
        if (!profileExists)
        {
            await transaction.RollbackAsync();
            return null;
        }

        await connection.ExecuteAsync(
            """
            INSERT INTO ApiKeyProfilePermissions (app_name, resource, action)
            VALUES (@AppName, @Resource, @Action)
            ON CONFLICT(app_name, resource, action) DO NOTHING;
            """,
            new { AppName = appName, Resource = resource, Action = action },
            transaction);
        await transaction.CommitAsync();
        return await GetByName(appName);
    }

    public static async Task<bool> RemovePermission(
        string appName,
        string resource,
        string action)
    {
        const string sql = """
            DELETE FROM ApiKeyProfilePermissions
            WHERE app_name = @AppName COLLATE NOCASE
                AND resource = @Resource
                AND action = @Action;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        return await connection.ExecuteAsync(
            sql,
            new { AppName = appName, Resource = resource, Action = action }) > 0;
    }

    private static async Task<IReadOnlyList<CreateApiKeyPermissionResponseModel>>
        GetPermissions(System.Data.IDbConnection connection, string appName)
    {
        const string sql = """
            SELECT resource AS Resource, action AS Action
            FROM ApiKeyProfilePermissions
            WHERE app_name = @AppName COLLATE NOCASE
            ORDER BY resource, action;
            """;

        return (await connection.QueryAsync<CreateApiKeyPermissionResponseModel>(
            sql,
            new { AppName = appName })).ToList();
    }

    private sealed class ProfilePermissionRow
    {
        public string? Resource { get; set; }

        public string? Action { get; set; }
    }
}
