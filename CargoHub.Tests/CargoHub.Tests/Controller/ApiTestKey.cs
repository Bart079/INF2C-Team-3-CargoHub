using Project.DataAccess;
using Project.Encryption;

internal static class ApiTestKey
{ //maakt een testkey aan voor de tests
    public const string ApiKey = "cargohub-test-api-key";
    private static readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));

    public static async Task Register(string appName, string? path = null)
    {
        AccountAcces.CreateTable(path);
        var account = await _accountacces.Create(new AccountModel
        {
            Role = "user",
            Naam = appName,
            Email = $"account-{Guid.NewGuid():N}@example.com"
        }, path);

        await UserAcces.Register(ApiKey, appName, account.AccountId, path);
    }
}
