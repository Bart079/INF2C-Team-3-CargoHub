using Project.DataAccess;
using Project.Migrations;

public sealed class RootAccountInitializationTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();

    public RootAccountInitializationTests()
    {
        _database.CreateSchema();
    }

    [Fact]
    public async Task RunAsync_CreatesRootAccountAndAccountsPermissionsOnlyOnce()
    {
        var credentials =
            await RootAccountInitialization.RunAsync(_database.Path);

        Assert.NotNull(credentials);
        Assert.Equal("CargoHub System Root", credentials.Name);
        Assert.Equal("root@cargohub.local", credentials.Email);

        var account = await AccountAcces.GetById(
            credentials.AccountId, _database.Path);
        Assert.NotNull(account);
        Assert.Equal("root", account.Role);

        var userId = await UserAcces.GetUserId(
            credentials.ApiKey, _database.Path);
        Assert.NotNull(userId);

        foreach (var action in new[] { "get", "post", "put", "delete" })
        {
            Assert.True(await UserEndpointPermissionAcces.HasPermission(
                userId.Value, "accounts", action, _database.Path));
        }

        var secondRun =
            await RootAccountInitialization.RunAsync(_database.Path);

        Assert.Null(secondRun);
        Assert.Single(await AccountAcces.GetAll(_database.Path));
    }

    public void Dispose() => _database.Dispose();
}
