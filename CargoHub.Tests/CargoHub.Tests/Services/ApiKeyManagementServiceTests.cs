public class ApiKeyManagementServiceTests
{
    private readonly ApiKeyManagementService _service = new();

    [Fact]
    public async Task CreateAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _service.CreateAsync(null, CancellationToken.None));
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
            AppName = appName,
            Permissions = [ValidPermission()]
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WithOverlongAppName_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = new string('a', 101),
            Permissions = [ValidPermission()]
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WithoutPermissionList_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = "Test integration",
            Permissions = null
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WithoutPermissions_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = "Test integration",
            Permissions = []
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WithUnsupportedAction_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = "Test integration",
            Permissions =
            [
                new CreateApiKeyPermissionRequestModel
                {
                    Resource = "items",
                    Action = "execute"
                }
            ]
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WithNullPermission_ThrowsArgumentNullException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = "Test integration",
            Permissions = [null]
        };

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WithoutResource_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = "Test integration",
            Permissions =
            [
                new CreateApiKeyPermissionRequestModel
                {
                    Resource = null,
                    Action = "get"
                }
            ]
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WithoutAction_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = "Test integration",
            Permissions =
            [
                new CreateApiKeyPermissionRequestModel
                {
                    Resource = "items",
                    Action = null
                }
            ]
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_WithUnknownResource_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 1,
            AppName = "Test integration",
            Permissions =
            [
                new CreateApiKeyPermissionRequestModel
                {
                    Resource = "unknown_resource",
                    Action = "get"
                }
            ]
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));

        Assert.Contains("Supported resources are:", exception.Message);
        Assert.Contains("items", exception.Message);
        Assert.Contains("orders", exception.Message);
    }

    [Fact]
    public async Task CreateAsync_WithInvalidAccountId_ThrowsArgumentException()
    {
        var request = new CreateApiKeyRequestModel
        {
            AccountId = 0,
            AppName = "Test integration",
            Permissions =
            [
                new CreateApiKeyPermissionRequestModel
                {
                    Resource = "items",
                    Action = "get"
                }
            ]
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request, CancellationToken.None));
    }

    private static CreateApiKeyPermissionRequestModel ValidPermission() =>
        new()
        {
            Resource = "items",
            Action = "get"
        };
}
