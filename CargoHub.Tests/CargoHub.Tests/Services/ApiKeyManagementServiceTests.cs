public class ApiKeyManagementServiceTests
{
    private readonly ApiKeyManagementService _service = new();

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
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = appName
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_WithOverlongAppName_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = new string('a', 101)
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));
    }

    [Fact]
    public async Task AddPermissionAsync_WithUnsupportedAction_ThrowsArgumentException()
    {
        var request = new AddApiKeyPermissionRequestModel
        {
            Resource = "items",
            Action = "execute"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.AddPermissionAsync(1, request));
    }

    [Fact]
    public async Task AddPermissionAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _service.AddPermissionAsync(1, null));
    }

    [Fact]
    public async Task AddPermissionAsync_WithInvalidId_ThrowsNotFound()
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
        var request = new AddApiKeyPermissionRequestModel
        {
            Resource = resource,
            Action = "get"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.AddPermissionAsync(1, request));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddPermissionAsync_WithoutAction_ThrowsArgumentException(
        string? action)
    {
        var request = new AddApiKeyPermissionRequestModel
        {
            Resource = "items",
            Action = action
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.AddPermissionAsync(1, request));
    }

    [Fact]
    public async Task DeleteAsync_WithInvalidUserId_ReturnsFalse()
    {
        var result = await _service.DeleteAsync(0);

        Assert.False(result);
    }
}
