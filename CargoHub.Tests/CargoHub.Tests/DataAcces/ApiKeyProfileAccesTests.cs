using Project.DataAccess;
using Project.Encryption;

public sealed class ApiKeyProfileAccesTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();
    
    private readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));

    public ApiKeyProfileAccesTests()
    {
        _database.CreateSchema();
    }

    [Fact]
    public async Task GetAll_ReturnsPermissionsAndProfilesWithoutPermissions()
    {
        Assert.True(await ApiKeyProfileAcces.Create(
            "Profile with permissions",
            "items",
            "get"));
        Assert.NotNull(await ApiKeyProfileAcces.AddPermission(
            "Profile with permissions",
            "orders",
            "post"));
        Assert.True(await ApiKeyProfileAcces.Create(
            "Empty profile",
            "clients",
            "get"));
        Assert.True(await ApiKeyProfileAcces.RemovePermission(
            "Empty profile",
            "clients",
            "get"));

        var profiles = await ApiKeyProfileAcces.GetAll();

        Assert.Equal(
            new[] { "Empty profile", "Profile with permissions" },
            profiles.Select(profile => profile.AppName));
        Assert.Empty(profiles[0].Permissions);
        Assert.Collection(
            profiles[1].Permissions,
            permission =>
            {
                Assert.Equal("items", permission.Resource);
                Assert.Equal("get", permission.Action);
            },
            permission =>
            {
                Assert.Equal("orders", permission.Resource);
                Assert.Equal("post", permission.Action);
            });
    }

    [Fact]
    public async Task HasPermissionAsync_ChecksIndividualAndProfilePermissions()
    {
        var account = await _database.CreateAccount();
        const string appName = "Combined permission test";
        Assert.True(await ApiKeyProfileAcces.Create(
            appName,
            "orders",
            "get"));
        var apiKey = await UserAcces.Create(appName, account.AccountId);
        var userId = await UserAcces.GetUserId(apiKey);
        Assert.NotNull(userId);
        await UserEndpointPermissionAcces.Grant(
            userId.Value,
            "items",
            "get");

        var service = new ApiKeyService(_accountacces);

        Assert.True(await service.HasPermissionAsync(
            userId.Value,
            "items",
            "get"));
        Assert.True(await service.HasPermissionAsync(
            userId.Value,
            "orders",
            "get"));
        Assert.False(await service.HasPermissionAsync(
            userId.Value,
            "clients",
            "get"));
    }

    public void Dispose() => _database.Dispose();
}
