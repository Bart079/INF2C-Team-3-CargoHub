using System.Security.Cryptography;
using System.Text;

namespace Project.DataAccess;

public static class UserAcces
{
    private const string _Table = "User";

    public static void CreateTable(string? path = null)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                user_id INTEGER PRIMARY KEY AUTOINCREMENT,
                api_key_hash TEXT NOT NULL UNIQUE,
                app_name TEXT NOT NULL,
                account_id INTEGER NOT NULL REFERENCES Account(account_id)
            );";

        using var connection = DatabaseConnection.CreateConnection(path);
        connection.Open();
        connection.Execute(sql);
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

    public static async Task<IEnumerable<UserModel>> GetAll(string? path = null)
    {
        const string sql = @"
            SELECT
                user_id AS ID,
                api_key_hash AS Api_Key_Hash,
                app_name AS App_Name,
                account_id AS AccountId
            FROM User;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QueryAsync<UserModel>(sql);
    }

    public static async Task<UserModel?> GetById(int id, string? path = null)
    {
        const string sql = @"
            SELECT
                user_id AS ID,
                api_key_hash AS Api_Key_Hash,
                app_name AS App_Name,
                account_id AS AccountId
            FROM User
            WHERE user_id = @id;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QueryFirstOrDefaultAsync<UserModel>(sql, new { id });
    }

    public static async Task<string> Create(
        string appName,
        int accountId,
        string? path = null)
    {
        if (string.IsNullOrWhiteSpace(appName))
            throw new ArgumentException("An app name is required.", nameof(appName));

        var apiKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await StoreApiKey(apiKey, appName, accountId, path);

        return apiKey;
    }

    public static async Task Register(
        string apiKey,
        string appName,
        int accountId,
        string? path = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new ArgumentException("An API key is required.", nameof(apiKey));
        if (string.IsNullOrWhiteSpace(appName))
            throw new ArgumentException("An app name is required.", nameof(appName));

        await StoreApiKey(apiKey, appName, accountId, path);
    }

    private static async Task StoreApiKey(
        string apiKey,
        string appName,
        int accountId,
        string? path)
    {
        var apiKeyHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));

        const string sql = @"
            INSERT INTO User (api_key_hash, app_name, account_id)
            VALUES (@ApiKeyHash, @AppName, @AccountId);";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        await connection.ExecuteAsync(
            sql,
            new { ApiKeyHash = apiKeyHash, AppName = appName, AccountId = accountId });
    }

    public static async Task<bool> IsValid(string apiKey, string? path = null)
    {
        return await GetUserId(apiKey, path) is not null;
    }

    public static async Task<int?> GetUserId(string apiKey, string? path = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return null;

        var apiKeyHash = HashApiKey(apiKey);

        const string sql = @"
            SELECT user_id
            FROM User
                WHERE api_key_hash = @ApiKeyHash
            LIMIT 1;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<int?>(
            sql, new { ApiKeyHash = apiKeyHash });
    }

    public static async Task<int?> GetAccountId(string apiKey, string? path = null)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return null;

        var apiKeyHash = HashApiKey(apiKey);

        const string sql = @"
            SELECT account_id
            FROM User
            WHERE api_key_hash = @ApiKeyHash
            LIMIT 1;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<int?>(
            sql, new { ApiKeyHash = apiKeyHash });
    }

    // Controleer de rol van het account dat bij deze API-key hoort.
    public static async Task<bool> HasAccountRole(
        int userId, string role, string? path = null)
    {
        const string sql = @"
            SELECT EXISTS(
                SELECT 1 FROM User u
                JOIN Account a ON a.account_id = u.account_id
                WHERE u.user_id = @UserId AND a.role = @Role
            );";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QuerySingleAsync<bool>(sql,
            new { UserId = userId, Role = role });
    }

    private static string HashApiKey(string apiKey) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));
}
