using Microsoft.AspNetCore.Http;
using Project.DataAccess;
using Project.Middleware;
using Project.Encryption;


public class RateLimitIdentityIntegrationTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();
    private readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));

    public RateLimitIdentityIntegrationTests()
    {
        _database.CreateSchema();
    }

    // Test of twee echte API-keys van hetzelfde account verschillende user-ID's doorgeven aan de volgende middleware.
    [Fact]
    public async Task ValidKeysForSameAccount_PassDifferentUserIdsToNextMiddleware()
    {
        var account = await _database.CreateAccount();
        var firstKey = await CreateAllowedKey(account.AccountId);
        var secondKey = await CreateAllowedKey(account.AccountId);
        var firstId = await UserAcces.GetUserId(firstKey, _database.Path);
        var secondId = await UserAcces.GetUserId(secondKey, _database.Path);
        var identities = new List<int?>();
        var middleware = new APIKeyMiddleware(context =>
        {
            Assert.Equal(account.AccountId, ApiRequestIdentity.GetAccountId(context));
            identities.Add(ApiRequestIdentity.GetUserId(context));
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(CreateRequest(firstKey), new ApiKeyService(_accountacces));
        await middleware.InvokeAsync(CreateRequest(secondKey), new ApiKeyService(_accountacces));

        Assert.NotNull(firstId);
        Assert.NotNull(secondId);
        Assert.NotEqual(firstId, secondId);
        Assert.Equal(new[] { firstId, secondId }, identities.ToArray());
    }

    // Test of een ontbrekende of ongeldige API-key geen identiteit krijgt en de volgende middleware niet bereikt.
    [Theory]
    [InlineData(null)]
    [InlineData("unknown-rate-limit-key")]
    public async Task InvalidKey_DoesNotPassIdentityToNextMiddleware(string? key)
    {
        var nextCalled = false;
        var middleware = new APIKeyMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var context = CreateRequest(key);

        await middleware.InvokeAsync(context, new ApiKeyService(_accountacces));

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.Null(ApiRequestIdentity.GetUserId(context));
        Assert.False(nextCalled);
    }

    private async Task<string> CreateAllowedKey(int accountId)
    {
        var key = await UserAcces.Create("Rate limit test", accountId, _database.Path);
        var userId = await UserAcces.GetUserId(key, _database.Path);
        Assert.NotNull(userId);
        await UserEndpointPermissionAcces.Grant(userId.Value, "clients", "get", _database.Path);
        return key;
    }

    private static DefaultHttpContext CreateRequest(string? key)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/v2/clients";
        context.Request.Method = "GET";
        context.Response.Body = new MemoryStream();
        if (key is not null)
            context.Request.Headers["X-API-KEY"] = key;
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask,
            new EndpointMetadataCollection(new RequirePermissionAttribute("clients")), "rate limit test"));
        return context;
    }

    public void Dispose() => _database.Dispose();
}
