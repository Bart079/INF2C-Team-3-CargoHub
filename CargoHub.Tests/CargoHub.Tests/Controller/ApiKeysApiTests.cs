using System.Net;
using System.Net.Http.Json;
using Dapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Project.DataAccess;
using Project.Migrations;

public sealed class ApiKeysApiTests : IDisposable
{
    private const string Route = "/api/v2/api-keys";
    private readonly AccessTestDatabase _database = new();
    private readonly WebApplicationFactory<Program> _factory;

    public ApiKeysApiTests()
    {
        _database.CreateSchema();
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));
    }

    [Fact]
    public async Task AdminCreatesKey_PersistsHashAndEndpointPermissions()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");
        var target = await CreateAccountAsync("user");
        var request = new CreateApiKeyRequestModel
        {
            AccountId = target.AccountId,
            AppName = "Warehouse integration",
            Permissions =
            [
                new CreateApiKeyPermissionRequestModel
                {
                    Resource = "items",
                    Action = "get"
                },
                new CreateApiKeyPermissionRequestModel
                {
                    Resource = "orders",
                    Action = "post"
                }
            ]
        };

        using var response = await adminClient.PostAsJsonAsync(Route, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var created = await response.Content.ReadFromJsonAsync<CreateApiKeyResponseModel>();
        Assert.NotNull(created);
        Assert.Equal(target.AccountId, created.AccountId);
        Assert.Equal("Warehouse integration", created.AppName);
        Assert.Equal(64, created.ApiKey.Length);
        Assert.Equal(2, created.Permissions.Count);

        var createdUserId = await UserAcces.GetUserId(created.ApiKey);
        Assert.NotNull(createdUserId);
        Assert.Equal(target.AccountId, await UserAcces.GetAccountId(created.ApiKey));
        Assert.True(await UserEndpointPermissionAcces.HasPermission(
            createdUserId.Value, "items", "get"));
        Assert.True(await UserEndpointPermissionAcces.HasPermission(
            createdUserId.Value, "orders", "post"));

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var storedHash = await connection.QuerySingleAsync<string>(
            "SELECT api_key_hash FROM User WHERE user_id = @UserId",
            new { UserId = createdUserId.Value });
        Assert.NotEqual(created.ApiKey, storedHash);

        using var secondResponse = await adminClient.PostAsJsonAsync(Route, request);
        var secondKey = await secondResponse.Content.ReadFromJsonAsync<CreateApiKeyResponseModel>();
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        Assert.NotNull(secondKey);
        Assert.NotEqual(created.ApiKey, secondKey.ApiKey);
    }

    [Theory]
    [InlineData("root")]
    [InlineData("user")]
    public async Task NonAdminWithPermission_CannotCreateKey(string role)
    {
        using var client = await CreateAuthenticatedClientAsync(role);
        var target = await CreateAccountAsync("user");
        var request = ValidRequest(target.AccountId);

        using var response = await client.PostAsJsonAsync(Route, request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AdminWithoutCreatePermission_CannotCreateKey()
    {
        using var client = await CreateAuthenticatedClientAsync("admin", grantPermission: false);
        var target = await CreateAccountAsync("user");

        using var response = await client.PostAsJsonAsync(
            Route,
            ValidRequest(target.AccountId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AdminCreatingKeyForUnknownAccount_ReturnsNotFound()
    {
        using var client = await CreateAuthenticatedClientAsync("admin");

        using var response = await client.PostAsJsonAsync(
            Route,
            ValidRequest(999999));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreationPermissionMigration_GrantsAdminButNotRoot()
    {
        var admin = await CreateAccountAsync("admin");
        var root = await CreateAccountAsync("root");
        var adminKey = await UserAcces.Create("Admin migration test", admin.AccountId);
        var rootKey = await UserAcces.Create("Root migration test", root.AccountId);
        var adminUserId = await UserAcces.GetUserId(adminKey);
        var rootUserId = await UserAcces.GetUserId(rootKey);
        Assert.NotNull(adminUserId);
        Assert.NotNull(rootUserId);

        ApiKeyCreationPermissionsMigration.Run(_database.Path);

        Assert.True(await UserEndpointPermissionAcces.HasPermission(
            adminUserId.Value, "api_keys", "post"));
        Assert.False(await UserEndpointPermissionAcces.HasPermission(
            rootUserId.Value, "api_keys", "post"));
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(
        string role,
        bool grantPermission = true)
    {
        var account = await CreateAccountAsync(role);
        var apiKey = await UserAcces.Create(
            $"API key endpoint test {Guid.NewGuid():N}",
            account.AccountId);
        var userId = await UserAcces.GetUserId(apiKey);
        Assert.NotNull(userId);

        if (grantPermission)
        {
            await UserEndpointPermissionAcces.Grant(
                userId.Value,
                "api_keys",
                "post");
        }

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-API-KEY", apiKey);
        return client;
    }

    private static Task<AccountModel> CreateAccountAsync(string role) =>
        AccountAcces.Create(new AccountModel
        {
            Role = role,
            Naam = $"Test {role} account",
            Email = $"{Guid.NewGuid():N}@example.com"
        });

    private static CreateApiKeyRequestModel ValidRequest(int accountId) =>
        new()
        {
            AccountId = accountId,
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

    public void Dispose()
    {
        _factory.Dispose();
        _database.Dispose();
    }
}
