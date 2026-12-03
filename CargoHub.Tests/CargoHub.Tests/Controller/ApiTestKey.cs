using Project.DataAccess;

internal static class ApiTestKey
{ //maakt een testkey aan voor de tests
    public const string ApiKey = "cargohub-test-api-key";

    public static async Task Register(string appName, string? path = null)
    {
        AccountAcces.CreateTable(path);
        var account = await AccountAcces.Create(new AccountModel
        {
            Role = "user",
            Naam = appName,
            Email = $"account-{Guid.NewGuid():N}@example.com"
        }, path);

        await UserAcces.Register(ApiKey, appName, account.AccountId, path);
    }
}
