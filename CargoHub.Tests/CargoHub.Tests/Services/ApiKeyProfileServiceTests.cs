public class ApiKeyProfileServiceTests
{
    private readonly ApiKeyProfileService _service = new();

    [Fact]
    public async Task CreateAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => _service.CreateAsync(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateAsync_WithoutAppName_ThrowsArgumentException(string? appName)
    {
        var request = new CreateApiKeyProfileRequestModel
        {
            AppName = appName,
            Resource = "items",
            Action = "get"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_WithOverlongAppName_ThrowsArgumentException()
    {
        var request = new CreateApiKeyProfileRequestModel
        {
            AppName = new string('a', 101),
            Resource = "items",
            Action = "get"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));
    }

    [Fact]
    public async Task CreateAsync_WithUnsupportedResource_ThrowsArgumentException()
    {
        var request = new CreateApiKeyProfileRequestModel
        {
            AppName = "Test",
            Resource = "unknown_resource",
            Action = "get"
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));

        Assert.Contains("Supported resources are:", exception.Message);
        Assert.Contains("items", exception.Message);
    }

    [Fact]
    public async Task CreateAsync_WithUnsupportedAction_ThrowsArgumentException()
    {
        var request = new CreateApiKeyProfileRequestModel
        {
            AppName = "Test",
            Resource = "items",
            Action = "execute"
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(request));
    }
}
