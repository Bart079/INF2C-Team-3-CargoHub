using Project.DataAccess;
using Project.Migrations;
using Project.Encryption;

// Gebruik alleen de tabellen die FR-5 nodig heeft, in een aparte tijdelijke database.
internal sealed class RateLimitConfigurationTestDatabase : IDisposable
{
    private readonly AccessTestDatabase _database = new();
    private readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));
    public string Path => _database.Path;

    public RateLimitConfigurationTestDatabase(bool migrate = true)
    {
        AccountAcces.CreateTable(Path);
        UserAcces.CreateTable(Path);
        UserEndpointPermissionAcces.CreateTable(Path);
        ApiKeyProfileAcces.CreateTable(Path);
        ClientAcces.CreateTable(Path);
        if (migrate)
            RateLimitConfigurationMigration.Run(Path);
    }

    public async Task<(string Key, int Id)> CreateKeyAsync(string role = "user", bool manage = false,
        string appName = "FR-5 test", int? accountId = null)
    {
        var id = accountId ?? (await _accountacces.Create(new AccountModel
        {
            Role = role,
            Naam = "FR-5 test",
            Email = $"{Guid.NewGuid():N}@example.com"
        }, Path)).AccountId;
        var key = await UserAcces.Create(appName, id, Path);
        var userId = (await UserAcces.GetUserId(key, Path))!.Value;
        await UserEndpointPermissionAcces.Grant(userId, "clients", "get", Path);
        if (manage)
            foreach (var action in new[] { "get", "post", "put", "delete" })
                await UserEndpointPermissionAcces.Grant(userId, "rate-limits", action, Path);
        return (key, userId);
    }

    // Bereid voor de echte opstarttest ook de oudere migraties voor, zonder de echte database te gebruiken.
    public async Task PrepareLegacyMigrationsAsync()
    {
        await CreateKeyAsync(appName: "Swagger");

        _database.CreateSchema();

        AccountPermissionsMigration.Run(Path);
        ApiKeyEndpointPermissionsMigration.Run(Path);
        SwaggerAccountPermissionsMigration.Run(Path);
        ApiKeyManagementMigration.Run(Path);
    }

    public void Dispose() => _database.Dispose();
}
