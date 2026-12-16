using System.Security.Cryptography;
using System.Text;
using Dapper;
using Project.DataAccess;

namespace Project.Migrations;

public sealed record RootAccountBootstrapCredentials(
    int AccountId,
    string Name,
    string Email,
    string ApiKey);

public static class RootAccountInitialization
{
    private const string MigrationId = "2026-12-16-root-account-v1";
    private const string AccountName = "CargoHub System Root";
    private const string AccountEmail = "root@cargohub.local";
    private const string ApiKeyAppName = "CargoHub root";
    private static readonly string[] Actions = ["get", "post", "put", "delete"];

    public static async Task<RootAccountBootstrapCredentials?> RunAsync(
        string? databasePath = null)
    {
        using var connection = DatabaseConnection.CreateConnection(databasePath);
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        await connection.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS SchemaMigrations (
                migration_id TEXT PRIMARY KEY,
                applied_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            """, transaction: transaction);

        var alreadyInitialized = await connection.ExecuteScalarAsync<bool>(
            """
            SELECT EXISTS(
                SELECT 1
                FROM SchemaMigrations
                WHERE migration_id = @MigrationId
            );
            """,
            new { MigrationId },
            transaction);

        if (alreadyInitialized)
        {
            await transaction.CommitAsync();
            return null;
        }

        var apiKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var apiKeyHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));

        var accountId = await connection.QuerySingleAsync<int>(
            """
            INSERT INTO Account (role, naam, email)
            VALUES ('root', @Name, @Email);
            SELECT last_insert_rowid();
            """,
            new { Name = AccountName, Email = AccountEmail },
            transaction);

        var userId = await connection.QuerySingleAsync<int>(
            """
            INSERT INTO User (api_key_hash, app_name, account_id, status)
            VALUES (@ApiKeyHash, @AppName, @AccountId, 'existing');
            SELECT last_insert_rowid();
            """,
            new
            {
                ApiKeyHash = apiKeyHash,
                AppName = ApiKeyAppName,
                AccountId = accountId
            },
            transaction);

        await connection.ExecuteAsync(
            """
            INSERT INTO UserEndpointPermissions (user_id, resource, action)
            VALUES (@UserId, 'accounts', @Action);
            """,
            Actions.Select(action => new { UserId = userId, Action = action }),
            transaction);

        await connection.ExecuteAsync(
            """
            INSERT INTO SchemaMigrations (migration_id)
            VALUES (@MigrationId);
            """,
            new { MigrationId },
            transaction);

        await transaction.CommitAsync();

        return new RootAccountBootstrapCredentials(
            accountId,
            AccountName,
            AccountEmail,
            apiKey);
    }
}
