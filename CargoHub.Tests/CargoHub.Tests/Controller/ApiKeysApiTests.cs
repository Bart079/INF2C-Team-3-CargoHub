using System.Net;
using System.Net.Http.Json;
using Dapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Project.DataAccess;
using Project.Encryption;

public class ApiKeysApiTests : IDisposable
{
    private const string Route = "/api/v2/api-keys";
    private const string ProfilesRoute = "/api/v2/api-key-profiles";
    private readonly AccessTestDatabase _database = new();
    private readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));
    private readonly WebApplicationFactory<Program> _factory;

    public ApiKeysApiTests()
    {
        _database.CreateSchema();
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));
    }

    [Fact]
    public async Task AdminCreatesKey_UsesProfilePermissionsWithoutCopyingThem()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");
        var target = await CreateAccountAsync("user");
        await SeedProfileAsync(
            "Warehouse integration",
            ("items", "get"),
            ("orders", "post"));
        var request = new CreateApiKeyRequestModel
        {
            AccountId = target.AccountId,
            AppName = "Warehouse integration"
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
        using var statusConnection = DatabaseConnection.CreateConnection();
        await statusConnection.OpenAsync();
        Assert.Equal(
            "existing",
            await statusConnection.QuerySingleAsync<string>(
                "SELECT status FROM User WHERE user_id = @UserId",
                new { UserId = createdUserId.Value }));
        var apiKeyService = new ApiKeyService(_accountacces);
        Assert.True(await apiKeyService.HasPermissionAsync(
            createdUserId.Value, "items", "get"));
        Assert.True(await apiKeyService.HasPermissionAsync(
            createdUserId.Value, "orders", "post"));
        Assert.False(await UserEndpointPermissionAcces.HasPermission(
            createdUserId.Value, "items", "get"));
        Assert.False(await UserEndpointPermissionAcces.HasPermission(
            createdUserId.Value, "orders", "post"));
        Assert.NotNull(await ApiKeyProfileAcces.AddPermission(
            "Warehouse integration",
            "items",
            "delete"));
        Assert.True(await apiKeyService.HasPermissionAsync(
            createdUserId.Value, "items", "delete"));
        Assert.False(await UserEndpointPermissionAcces.HasPermission(
            createdUserId.Value, "items", "delete"));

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
        Assert.Contains(
            "Account with ID 999999 was not found",
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AdminCreatingKeyForRootAccount_IsRejected()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");
        var rootAccount = await CreateAccountAsync("root");
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var existingKeyCount = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM User");

        using var response = await adminClient.PostAsJsonAsync(
            Route,
            ValidRequest(rootAccount.AccountId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            existingKeyCount,
            await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM User"));
    }

    [Fact]
    public async Task AdminCreatingKeyForUnknownAppName_ReturnsNotFound()
    {
        using var client = await CreateAuthenticatedClientAsync("admin");
        var target = await CreateAccountAsync("user");

        using var response = await client.PostAsJsonAsync(
            Route,
            ValidRequest(target.AccountId));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(
            "API-key profile",
            await response.Content.ReadAsStringAsync());
        Assert.Contains(
            "Test integration",
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AdminManagesProfilesAndCreatedKeyUsesProfilePermissions()
    {
        using var adminClient = await CreateAuthenticatedClientAsync(
            "admin",
            permissionAction: "get",
            additionalPermissionActions: new[] { "post", "delete" });
        var adminKey = adminClient.DefaultRequestHeaders
            .GetValues("X-API-KEY")
            .Single();
        var adminUserId = await UserAcces.GetUserId(adminKey);
        Assert.NotNull(adminUserId);

        using var createProfileResponse = await adminClient.PostAsJsonAsync(
            ProfilesRoute,
            new CreateApiKeyProfileRequestModel
            {
                AppName = "Dashboard",
                Resource = "items",
                Action = "get"
            });
        Assert.Equal(HttpStatusCode.Created, createProfileResponse.StatusCode);

        using var duplicateProfileResponse = await adminClient.PostAsJsonAsync(
            ProfilesRoute,
            new CreateApiKeyProfileRequestModel
            {
                AppName = "Dashboard",
                Resource = "items",
                Action = "get"
            });
        Assert.Equal(HttpStatusCode.Conflict, duplicateProfileResponse.StatusCode);
        Assert.Contains(
            "already exists",
            await duplicateProfileResponse.Content.ReadAsStringAsync());

        using var addPermissionResponse = await adminClient.PostAsJsonAsync(
            $"{ProfilesRoute}/Dashboard/permissions",
            new AddApiKeyProfilePermissionRequestModel
            {
                Resource = "orders",
                Action = "post"
            });
        Assert.Equal(HttpStatusCode.OK, addPermissionResponse.StatusCode);

        using var listProfilesResponse = await adminClient.GetAsync(ProfilesRoute);
        Assert.Equal(HttpStatusCode.OK, listProfilesResponse.StatusCode);
        var profiles = await listProfilesResponse.Content
            .ReadFromJsonAsync<List<ApiKeyProfileModel>>();
        Assert.NotNull(profiles);
        var profile = Assert.Single(profiles, item => item.AppName == "Dashboard");
        Assert.Contains(profile.Permissions, permission =>
            permission.Resource == "items" && permission.Action == "get");
        Assert.Contains(profile.Permissions, permission =>
            permission.Resource == "orders" && permission.Action == "post");

        var target = await CreateAccountAsync("user");
        using var createKeyResponse = await adminClient.PostAsJsonAsync(
            Route,
            new CreateApiKeyRequestModel
            {
                AccountId = target.AccountId,
                AppName = "Dashboard"
            });
        Assert.Equal(HttpStatusCode.Created, createKeyResponse.StatusCode);
        var created = await createKeyResponse.Content
            .ReadFromJsonAsync<CreateApiKeyResponseModel>();
        Assert.NotNull(created);
        Assert.Equal(2, created.Permissions.Count);

        using var removePermissionResponse = await adminClient.DeleteAsync(
            $"{ProfilesRoute}/Dashboard/permissions/orders/post");
        Assert.Equal(HttpStatusCode.NoContent, removePermissionResponse.StatusCode);
        Assert.False(await new ApiKeyService(_accountacces).HasPermissionAsync(
            created.UserId,
            "orders",
            "post"));
        Assert.True(await new ApiKeyService(_accountacces).HasPermissionAsync(
            created.UserId,
            "items",
            "get"));

        using var removeMissingPermissionResponse = await adminClient.DeleteAsync(
            $"{ProfilesRoute}/Dashboard/permissions/orders/post");
        Assert.Equal(
            HttpStatusCode.NotFound,
            removeMissingPermissionResponse.StatusCode);
        Assert.Contains(
            "orders:post",
            await removeMissingPermissionResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RootCannotListApiKeyProfiles()
    {
        using var rootClient = await CreateAuthenticatedClientAsync(
            "root",
            permissionAction: "get");

        using var response = await rootClient.GetAsync(ProfilesRoute);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AdminAddingPermissionToUnknownProfile_ReturnsNotFound()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");

        using var response = await adminClient.PostAsJsonAsync(
            $"{ProfilesRoute}/Missing/permissions",
            new AddApiKeyProfilePermissionRequestModel
            {
                Resource = "items",
                Action = "get"
            });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(
            "API-key profile 'Missing' was not found",
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AdminAddsPermissionToExistingKey_AndDuplicateIsNotStoredTwice()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");
        var target = await CreateAccountAsync("user");
        var apiKey = await UserAcces.Create("Existing key permission test", target.AccountId);
        var userId = await UserAcces.GetUserId(apiKey);
        Assert.NotNull(userId);
        var request = new AddApiKeyPermissionRequestModel
        {
            Resource = "items",
            Action = "get"
        };

        using var response = await adminClient.PostAsJsonAsync(
            $"{Route}/{userId.Value}/permissions",
            request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var permission = await response.Content
            .ReadFromJsonAsync<CreateApiKeyPermissionResponseModel>();
        Assert.NotNull(permission);
        Assert.Equal("items", permission.Resource);
        Assert.Equal("get", permission.Action);

        using var duplicateResponse = await adminClient.PostAsJsonAsync(
            $"{Route}/{userId.Value}/permissions",
            request);

        Assert.Equal(HttpStatusCode.OK, duplicateResponse.StatusCode);
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        Assert.Equal(
            1,
            await connection.ExecuteScalarAsync<int>(
                """
                SELECT COUNT(*)
                FROM UserEndpointPermissions
                WHERE user_id = @UserId
                    AND resource = 'items'
                    AND action = 'get'
                """,
                new { UserId = userId.Value }));
    }

    [Fact]
    public async Task RootWithCreatePermission_CannotAddPermissionToExistingKey()
    {
        using var rootClient = await CreateAuthenticatedClientAsync("root");
        var target = await CreateAccountAsync("user");
        var apiKey = await UserAcces.Create("Root protected permission test", target.AccountId);
        var userId = await UserAcces.GetUserId(apiKey);
        Assert.NotNull(userId);

        using var response = await rootClient.PostAsJsonAsync(
            $"{Route}/{userId.Value}/permissions",
            new AddApiKeyPermissionRequestModel
            {
                Resource = "items",
                Action = "get"
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(await UserEndpointPermissionAcces.HasPermission(
            userId.Value,
            "items",
            "get"));
    }

    [Fact]
    public async Task AdminCannotAddPermissionToMissingOrDeletedKey()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");
        var target = await CreateAccountAsync("user");
        var deletedApiKey = await UserAcces.Create(
            "Deleted key permission test",
            target.AccountId);
        var deletedUserId = await UserAcces.GetUserId(deletedApiKey);
        Assert.NotNull(deletedUserId);
        Assert.True(await UserAcces.SoftDelete(deletedUserId.Value));
        var request = new AddApiKeyPermissionRequestModel
        {
            Resource = "items",
            Action = "get"
        };

        using var missingResponse = await adminClient.PostAsJsonAsync(
            $"{Route}/999999/permissions",
            request);
        using var deletedResponse = await adminClient.PostAsJsonAsync(
            $"{Route}/{deletedUserId.Value}/permissions",
            request);

        Assert.Equal(
            HttpStatusCode.NotFound,
            missingResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deletedResponse.StatusCode);
        Assert.Contains(
            "API key with ID 999999 was not found",
            await missingResponse.Content.ReadAsStringAsync());
        Assert.Contains(
            $"Active API key with ID {deletedUserId.Value} was not found",
            await deletedResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AdminCannotAddPermissionToRootAccountKey()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");
        var rootAccount = await CreateAccountAsync("root");
        var apiKey = await UserAcces.Create(
            "Root account permission protection test",
            rootAccount.AccountId);
        var userId = await UserAcces.GetUserId(apiKey);
        Assert.NotNull(userId);

        using var response = await adminClient.PostAsJsonAsync(
            $"{Route}/{userId.Value}/permissions",
            new AddApiKeyPermissionRequestModel
            {
                Resource = "items",
                Action = "get"
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(await UserEndpointPermissionAcces.HasPermission(
            userId.Value,
            "items",
            "get"));
    }

    [Fact]
    public async Task AdminCannotAddUnsupportedPermissionToExistingKey()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");
        var target = await CreateAccountAsync("user");
        var apiKey = await UserAcces.Create("Invalid permission test", target.AccountId);
        var userId = await UserAcces.GetUserId(apiKey);
        Assert.NotNull(userId);

        using var response = await adminClient.PostAsJsonAsync(
            $"{Route}/{userId.Value}/permissions",
            new AddApiKeyPermissionRequestModel
            {
                Resource = "items",
                Action = "execute"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await UserEndpointPermissionAcces.HasPermission(
            userId.Value,
            "items",
            "execute"));
    }

    [Fact]
    public async Task AdminCannotCreateKeyFromProfileWithoutPermissions()
    {
        using var adminClient = await CreateAuthenticatedClientAsync("admin");
        var target = await CreateAccountAsync("user");
        using (var connection = DatabaseConnection.CreateConnection())
        {
            await connection.OpenAsync();
            await connection.ExecuteAsync(
                "INSERT INTO ApiKeyProfiles (app_name) VALUES ('Empty profile')");
        }

        using var response = await adminClient.PostAsJsonAsync(
            Route,
            new CreateApiKeyRequestModel
            {
                AccountId = target.AccountId,
                AppName = "Empty profile"
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AdminDeletesKey_SoftDeletesAndRejectsFutureAuthentication()
    {
        using var adminClient = await CreateAuthenticatedClientAsync(
            "admin",
            permissionAction: "delete");
        var target = await CreateAccountAsync("user");
        var targetKey = await UserAcces.Create(
            "Key to soft-delete",
            target.AccountId);
        var targetUserId = await UserAcces.GetUserId(targetKey);
        Assert.NotNull(targetUserId);
        await UserEndpointPermissionAcces.Grant(
            targetUserId.Value,
            "items",
            "get");

        using var response = await adminClient.DeleteAsync(
            $"{Route}/{targetUserId.Value}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await UserAcces.GetUserId(targetKey));
        Assert.True(await UserEndpointPermissionAcces.HasPermission(
            targetUserId.Value,
            "items",
            "get"));

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        Assert.Equal(
            "deleted",
            await connection.QuerySingleAsync<string>(
                "SELECT status FROM User WHERE user_id = @UserId",
                new { UserId = targetUserId.Value }));
        Assert.True(await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM User WHERE user_id = @UserId)",
            new { UserId = targetUserId.Value }));

        using var deletedKeyClient = _factory.CreateClient();
        deletedKeyClient.DefaultRequestHeaders.Add("X-API-KEY", targetKey);
        using var rejectedResponse = await deletedKeyClient.GetAsync("/api/v2/items");
        Assert.Equal(HttpStatusCode.Unauthorized, rejectedResponse.StatusCode);
    }

    [Fact]
    public async Task RootWithDeletePermission_CannotDeleteKey()
    {
        using var rootClient = await CreateAuthenticatedClientAsync(
            "root",
            permissionAction: "delete");
        var target = await CreateAccountAsync("user");
        var targetKey = await UserAcces.Create("Key protected from root", target.AccountId);
        var targetUserId = await UserAcces.GetUserId(targetKey);
        Assert.NotNull(targetUserId);

        using var response = await rootClient.DeleteAsync(
            $"{Route}/{targetUserId.Value}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(targetUserId, await UserAcces.GetUserId(targetKey));
    }

    [Fact]
    public async Task AdminDeletingUnknownKey_ReturnsNotFound()
    {
        using var adminClient = await CreateAuthenticatedClientAsync(
            "admin",
            permissionAction: "delete");

        using var response = await adminClient.DeleteAsync($"{Route}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(
            "API key with ID 999999 was not found",
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AdminCannotDeleteKeyBelongingToRootAccount()
    {
        using var adminClient = await CreateAuthenticatedClientAsync(
            "admin",
            permissionAction: "delete");
        var rootAccount = await CreateAccountAsync("root");
        var apiKey = await UserAcces.Create(
            "Root account delete protection test",
            rootAccount.AccountId);
        var userId = await UserAcces.GetUserId(apiKey);
        Assert.NotNull(userId);

        using var response = await adminClient.DeleteAsync(
            $"{Route}/{userId.Value}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(userId, await UserAcces.GetUserId(apiKey));
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(
        string role,
        bool grantPermission = true,
        string permissionAction = "post",
        string[]? additionalPermissionActions = null)
    {
        var account = await CreateAccountAsync(role);
        var apiKey = await UserAcces.Create(
            $"API key endpoint test {Guid.NewGuid():N}",
            account.AccountId);
        var userId = await UserAcces.GetUserId(apiKey);
        Assert.NotNull(userId);

        if (grantPermission)
        {
            var permissions = new[] { permissionAction }
                .Concat(additionalPermissionActions ?? Array.Empty<string>())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(action => new
                {
                    UserId = userId.Value,
                    Resource = "api_keys",
                    Action = action
                });

            using var connection = DatabaseConnection.CreateConnection(
                _database.Path);
            await connection.OpenAsync();
            using var transaction = await connection.BeginTransactionAsync();
            await connection.ExecuteAsync(
                """
                INSERT INTO UserEndpointPermissions (user_id, resource, action)
                VALUES (@UserId, @Resource, @Action);
                """,
                permissions,
                transaction);
            await transaction.CommitAsync();
        }

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-API-KEY", apiKey);
        return client;
    }

    private Task<AccountModel> CreateAccountAsync(string role) =>
        _accountacces.Create(new AccountModel
        {
            Role = role,
            Naam = $"Test {role} account",
            Email = $"{Guid.NewGuid():N}@example.com"
        }, _database.Path);

    private static CreateApiKeyRequestModel ValidRequest(int accountId) =>
        new()
        {
            AccountId = accountId,
            AppName = "Test integration"
        };

    private async Task SeedProfileAsync(
        string appName,
        params (string Resource, string Action)[] permissions)
    {
        Assert.NotEmpty(permissions);
        using var connection = DatabaseConnection.CreateConnection(
            _database.Path);
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync(
            "INSERT INTO ApiKeyProfiles (app_name) VALUES (@AppName);",
            new { AppName = appName },
            transaction);
        await connection.ExecuteAsync(
            """
            INSERT INTO ApiKeyProfilePermissions (app_name, resource, action)
            VALUES (@AppName, @Resource, @Action);
            """,
            permissions.Select(permission => new
            {
                AppName = appName,
                permission.Resource,
                permission.Action
            }),
            transaction);
        await transaction.CommitAsync();
    }

    public void Dispose()
    {
        _factory.Dispose();
        _database.Dispose();
    }
}
