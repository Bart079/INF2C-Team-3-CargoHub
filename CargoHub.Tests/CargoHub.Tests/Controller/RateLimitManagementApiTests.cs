using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Project.DataAccess;
using Project.Migrations;
using static RateLimitConfigurationTestModels;

public class RateLimitManagementApiTests : IDisposable
{
    private const string Management = "/api/v2/rate-limits";
    private readonly RateLimitConfigurationTestDatabase _database = new(migrate: false);

    private void Migrate() => RateLimitConfigurationMigration.Run(_database.Path);

    // Test de hele CRUD-flow met dezelfde server en controleer de Location-header.
    [Fact]
    public async Task Crud_ReturnsExpectedStatusesAndBodies()
    {
        Migrate();
        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        using var factory = new TestFactory();
        using var client = factory.CreateClient();
        using var empty = await Send(client, HttpMethod.Get, Management, admin);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Empty((await empty.Content.ReadFromJsonAsync<RateLimitConfigurationModel[]>())!);
        var created = await Create(client, admin, Configuration());
        using var get = await Send(client, HttpMethod.Get, $"{Management}/{created.Id}", admin);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(3, (await get.Content.ReadFromJsonAsync<RateLimitConfigurationModel>())!.PermitLimit);
        await Expect(client, HttpMethod.Put, $"{Management}/{created.Id}", admin, HttpStatusCode.NoContent, Configuration(5));
        using var all = await Send(client, HttpMethod.Get, Management, admin);
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Equal(5, Assert.Single((await all.Content.ReadFromJsonAsync<RateLimitConfigurationModel[]>())!).PermitLimit);
        await Expect(client, HttpMethod.Delete, $"{Management}/{created.Id}", admin, HttpStatusCode.NoContent);
        await Expect(client, HttpMethod.Get, $"{Management}/{created.Id}", admin, HttpStatusCode.NotFound);
        await Expect(client, HttpMethod.Put, $"{Management}/{created.Id}", admin, HttpStatusCode.NotFound, Configuration());
        await Expect(client, HttpMethod.Delete, $"{Management}/{created.Id}", admin, HttpStatusCode.NotFound);
        Assert.Empty(await RateLimitConfigurationAcces.GetAll(_database.Path));
    }

    // Test ongeldige configuraties op HTTP-niveau en controleer dat niets is opgeslagen.
    [Fact]
    public async Task InvalidInput_Returns400WithoutSaving()
    {
        Migrate();
        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        using var factory = new TestFactory();
        using var client = factory.CreateClient();
        foreach (var model in new[] { Configuration(0), Configuration(window: -1),
            Configuration(window: 1, segments: 2), Configuration(method: "BREW"),
            Configuration(route: "/api/v2/missing"), Configuration(userId: 99999) })
        {
            using var response = await Send(client, HttpMethod.Post, Management, admin, model);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(400, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);
        }
        var created = await Create(client, admin, Configuration());
        await Expect(client, HttpMethod.Put, $"{Management}/{created.Id}", admin, HttpStatusCode.BadRequest, Configuration(0));
        Assert.Equal(3, Assert.Single(await RateLimitConfigurationAcces.GetAll(_database.Path)).PermitLimit);
    }

    // Test HTTP 409 bij dubbele POST en PUT, zonder bestaande records te wijzigen.
    [Fact]
    public async Task DuplicateConfiguration_Returns409()
    {
        Migrate();
        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        using var factory = new TestFactory();
        using var client = factory.CreateClient();
        await Create(client, admin, Configuration());
        var other = await Create(client, admin, Configuration(4, route: ClientTest));
        using var duplicate = await Send(client, HttpMethod.Post, Management, admin, Configuration(9));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(409, (await duplicate.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);
        await Expect(client, HttpMethod.Put, $"{Management}/{other.Id}", admin, HttpStatusCode.Conflict, Configuration(9));
        var rows = (await RateLimitConfigurationAcces.GetAll(_database.Path)).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(3, rows[0].PermitLimit);
        Assert.Equal(ClientTest, rows[1].Route);
    }

    // Test alle beheeracties met ontbrekende authenticatie, verkeerde rol of ontbrekende permissions.
    [Fact]
    public async Task Authorization_RequiresBothAdminRoleAndPermissions()
    {
        Migrate();
        var (user, _) = await _database.CreateKeyAsync(manage: true);
        var (manager, _) = await _database.CreateKeyAsync("manager", manage: true);
        var (adminWithoutPermission, _) = await _database.CreateKeyAsync("admin");
        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        using var factory = new TestFactory();
        using var client = factory.CreateClient();
        var row = await Create(client, admin, Configuration());
        foreach (var (key, status) in new (string?, HttpStatusCode)[]
        {
            (null, HttpStatusCode.Unauthorized), ("invalid-key", HttpStatusCode.Unauthorized),
            (user, HttpStatusCode.Forbidden), (manager, HttpStatusCode.Forbidden),
            (adminWithoutPermission, HttpStatusCode.Forbidden)
        })
        {
            await Expect(client, HttpMethod.Get, Management, key, status);
            await Expect(client, HttpMethod.Get, $"{Management}/{row.Id}", key, status);
            await Expect(client, HttpMethod.Post, Management, key, status, Configuration(5, route: ClientTest));
            await Expect(client, HttpMethod.Put, $"{Management}/{row.Id}", key, status, Configuration(5));
            await Expect(client, HttpMethod.Delete, $"{Management}/{row.Id}", key, status);
        }
        Assert.Equal(3, Assert.Single(await RateLimitConfigurationAcces.GetAll(_database.Path)).PermitLimit);
    }

    // Test dat POST, PUT en DELETE direct de echte limiter veranderen, zonder timers af te wachten.
    [Fact]
    public async Task DynamicCrud_ChangesLiveLimiterWithoutRestart()
    {
        Migrate();
        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        var (key, _) = await _database.CreateKeyAsync();
        using var factory = new TestFactory();
        using var client = factory.CreateClient();
        await Exhaust(client, key, Clients, 8);
        var created = await Create(client, admin, Configuration(2));
        await Exhaust(client, key, Clients, 2);
        await Expect(client, HttpMethod.Put, $"{Management}/{created.Id}", admin, HttpStatusCode.NoContent, Configuration(3));
        await Exhaust(client, key, Clients, 3);
        await Expect(client, HttpMethod.Delete, $"{Management}/{created.Id}", admin, HttpStatusCode.NoContent);
        await Exhaust(client, key, Clients, 8);
    }

    // Test voorrang, onafhankelijke tellers en fallback met twee API-keys van hetzelfde account.
    [Fact]
    public async Task SpecificOverride_UsesOwnLimitAndKeepsOtherCounter()
    {
        Migrate();
        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        var (first, firstId) = await _database.CreateKeyAsync();
        var accountId = (await UserAcces.GetAccountId(first, _database.Path))!.Value;
        var (second, _) = await _database.CreateKeyAsync(accountId: accountId);
        using var factory = new TestFactory();
        using var client = factory.CreateClient();
        await Create(client, admin, Configuration(3));
        await Exhaust(client, second, Clients, 3);
        var specific = await Create(client, admin, Configuration(1, firstId));
        await Exhaust(client, first, Clients, 1);
        await Expect(client, HttpMethod.Get, Clients, second, HttpStatusCode.TooManyRequests);
        await Expect(client, HttpMethod.Delete, $"{Management}/{specific.Id}", admin, HttpStatusCode.NoContent);
        await Exhaust(client, first, Clients, 3);
        await Expect(client, HttpMethod.Get, Clients, second, HttpStatusCode.TooManyRequests);
    }

    // Test dat een wijziging de teller van een ander endpoint niet reset.
    [Fact]
    public async Task UpdatingEndpoint_PreservesUnrelatedCounter()
    {
        Migrate();
        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        var (key, _) = await _database.CreateKeyAsync();
        using var factory = new TestFactory();
        using var client = factory.CreateClient();
        var row = await Create(client, admin, Configuration(2));
        await Create(client, admin, Configuration(1, route: ClientTest));
        await Exhaust(client, key, ClientTest, 1);
        await Expect(client, HttpMethod.Put, $"{Management}/{row.Id}", admin, HttpStatusCode.NoContent, Configuration(3));
        await Expect(client, HttpMethod.Get, ClientTest, key, HttpStatusCode.TooManyRequests);
        await Exhaust(client, key, Clients, 3);
    }

    // Test dat een geconfigureerd routepatroon geldt voor verschillende resource-IDs.
    [Fact]
    public async Task ConfiguredRoutePattern_SharesLimitAcrossResourceIds()
    {
        Migrate();
        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        var (key, _) = await _database.CreateKeyAsync();
        using var factory = new TestFactory();
        using var client = factory.CreateClient();
        await Create(client, admin, Configuration(1, route: Clients + "/{id:int}"));
        // De database is leeg: de eerste request bereikt de controller en krijgt 404.
        await Expect(client, HttpMethod.Get, Clients + "/1", key, HttpStatusCode.NotFound);
        await Expect(client, HttpMethod.Get, Clients + "/2", key, HttpStatusCode.TooManyRequests);
        await Expect(client, HttpMethod.Get, Clients, key, HttpStatusCode.OK);
    }

    // Test de echte opstartlogica met een tijdelijke database en twee aparte serverinstanties.
    [Fact]
    public async Task Restart_LoadsPersistedLimitBeforeFirstRequest()
    {
        await _database.PrepareLegacyMigrationsAsync();
        await AccountAcces.Create(new AccountModel
        {
            Role = "manager",
            Naam = "floormanager1",
            Email = "test-floormanager@example.com"
        }, _database.Path);

        var (admin, _) = await _database.CreateKeyAsync("admin", manage: true);
        var (key, _) = await _database.CreateKeyAsync();
        int id;
        using (var first = new TestFactory("Production"))
        using (var client = first.CreateClient())
        {
            id = (await Create(client, admin, Configuration(2))).Id;
            await Exhaust(client, key, Clients, 2);
        }
        using var second = new TestFactory("Production");
        using var restartedClient = second.CreateClient();
        await Exhaust(restartedClient, key, Clients, 2);
        using var response = await Send(restartedClient, HttpMethod.Get, $"{Management}/{id}", admin);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, (await response.Content.ReadFromJsonAsync<RateLimitConfigurationModel>())!.PermitLimit);
    }

    private static async Task<RateLimitConfigurationModel> Create(HttpClient client, string key, RateLimitConfigurationModel model)
    {
        using var response = await Send(client, HttpMethod.Post, Management, key, model);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<RateLimitConfigurationModel>();
        Assert.NotNull(created);
        Assert.EndsWith($"{Management}/{created.Id}", response.Headers.Location?.ToString() ?? "");
        return created;
    }

    private static async Task Exhaust(HttpClient client, string key, string path, int permits)
    {
        for (int i = 0; i < permits; i++)
            await Expect(client, HttpMethod.Get, path, key, HttpStatusCode.OK);
        await Expect(client, HttpMethod.Get, path, key, HttpStatusCode.TooManyRequests);
    }

    private static async Task Expect(HttpClient client, HttpMethod method, string path, string? key,
        HttpStatusCode status, RateLimitConfigurationModel? model = null)
    {
        using var response = await Send(client, method, path, key, model);
        Assert.Equal(status, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path,
        string? key, RateLimitConfigurationModel? model = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (key is not null)
            request.Headers.Add("X-API-KEY", key);
        if (model is not null)
            request.Content = JsonContent.Create(model);
        return await client.SendAsync(request);
    }

    public void Dispose() => _database.Dispose();

    private sealed class TestFactory(string environment = "Testing") : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:PermitLimit"] = "8",
                ["RateLimiting:WindowSeconds"] = "3600",
                ["RateLimiting:SegmentsPerWindow"] = "1",
                ["Performance:DiscordWebhookUrl"] = "",
                ["Performance:ThresholdMs"] = "100000",
                ["Resend:Enable"] = "false"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPerformanceLogService>();
                services.AddSingleton<IPerformanceLogService>(new NoOpPerformanceLog());
                services.RemoveAll<IAccessLogService>();
                services.AddSingleton<IAccessLogService>(new NoOpAccessLog());
            });
        }
    }

    private sealed class NoOpPerformanceLog : IPerformanceLogService
    {
        public Task LogAsync(PerformanceLogEntry entry) => Task.CompletedTask;
    }

    private sealed class NoOpAccessLog : IAccessLogService
    {
        public Task LogAsync(AccessLogEntryModel entry) => Task.CompletedTask;
        public Task<IReadOnlyList<AccessLogEntryModel>> GetAuditEntriesAsync(DateTimeOffset from, DateTimeOffset to)
            => Task.FromResult<IReadOnlyList<AccessLogEntryModel>>(Array.Empty<AccessLogEntryModel>());
    }
}
