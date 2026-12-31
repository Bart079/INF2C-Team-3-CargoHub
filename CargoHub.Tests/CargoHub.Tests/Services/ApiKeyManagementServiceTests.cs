using Project.DataAccess;
using Project.Encryption;

public class ApiKeyManagementServiceTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();
    private readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));
    private readonly ApiKeyManagementService _service;

    public ApiKeyManagementServiceTests()
    {
        _database.CreateSchema();
        _service = new ApiKeyManagementService(_accountacces);
    }

    [Fact]
    public async Task CreateAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _service.CreateAsync(null));
    }

    [Fact]
    public async Task CreateAsync_WithInvalidAccountId_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 0,
            AppName = "Test integration"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateAsync_WithoutAppName_ThrowsArgumentException(string? appName)
    {
        var account = await CreateAccountAsync();
        var request = new CreateApiKeyRequestModel
        {
            AccountId = account.AccountId,
            AppName = appName
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_WithOverlongAppName_ThrowsArgumentException()
    {
        var account = await CreateAccountAsync();
        var request = new CreateApiKeyRequestModel
        {
            AccountId = account.AccountId,
            AppName = new string('a', 101)
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));
    }

    [Fact]
    public async Task AddPermissionAsync_WithUnsupportedAction_ThrowsArgumentException()
    {
        var userId = await CreateApiKeyUserAsync();
        var request = new AddApiKeyPermissionRequestModel
        {
            Resource = "items",
            Action = "execute"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.AddPermissionAsync(userId, request));
    }

    [Fact]
    public async Task AddPermissionAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _service.AddPermissionAsync(1, null));
    }

    [Fact]
    public async Task AddPermissionAsync_WithUnknownId_ThrowsKeyNotFound()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => _service.AddPermissionAsync(
                0,
                new AddApiKeyPermissionRequestModel
                {
                    Resource = "items",
                    Action = "get"
                }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddPermissionAsync_WithoutResource_ThrowsArgumentException(
        string? resource)
    {
        var userId = await CreateApiKeyUserAsync();
        var request = new AddApiKeyPermissionRequestModel
        {
            Resource = resource,
            Action = "get"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.AddPermissionAsync(userId, request));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddPermissionAsync_WithoutAction_ThrowsArgumentException(
        string? action)
    {
        var userId = await CreateApiKeyUserAsync();
        var request = new AddApiKeyPermissionRequestModel
        {
            Resource = "items",
            Action = action
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.AddPermissionAsync(userId, request));
    }

    [Fact]
    public async Task DeleteAsync_WithInvalidUserId_ReturnsFalse()
    {
        var result = await _service.DeleteAsync(0);

        Assert.False(result);
    }

    [Fact]
    public async Task CreateAsync_ForRootAccount_ThrowsUnauthorizedAccess()
    {
        var rootAccount = await CreateAccountAsync("root");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _service.CreateAsync(new CreateApiKeyRequestModel
            {
                AccountId = rootAccount.AccountId,
                AppName = "Test integration"
            }));
    }

    [Fact]
    public async Task AddPermissionAsync_ForRootAccountKey_ThrowsUnauthorizedAccess()
    {
        var userId = await CreateApiKeyUserAsync("root");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _service.AddPermissionAsync(
                userId,
                new AddApiKeyPermissionRequestModel
                {
                    Resource = "items",
                    Action = "get"
                }));
    }

    [Fact]
    public async Task DeleteAsync_ForRootAccountKey_ThrowsUnauthorizedAccess()
    {
        var userId = await CreateApiKeyUserAsync("root");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _service.DeleteAsync(userId));
        Assert.True(await UserAcces.IsActive(userId));
    }

    private Task<AccountModel> CreateAccountAsync(string role = "user") =>
        _accountacces.Create(new AccountModel
        {
            Role = role,
            Naam = $"Test {role} account",
            Email = $"{Guid.NewGuid():N}@example.com"
        });

    private async Task<int> CreateApiKeyUserAsync(string role = "user")
    {
        var account = await CreateAccountAsync(role);
        var apiKey = await UserAcces.Create(
            $"Test API key {Guid.NewGuid():N}",
            account.AccountId);
        return await UserAcces.GetUserId(apiKey)
            ?? throw new InvalidOperationException(
                "The test API key could not be retrieved.");
    }

    public void Dispose() => _database.Dispose();
}
