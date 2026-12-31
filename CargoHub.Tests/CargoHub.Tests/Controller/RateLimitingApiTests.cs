using System.Diagnostics;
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

public class RateLimitingApiTests : IDisposable
{
    private const string Clients = "/api/v2/clients";
    private readonly AccessTestDatabase _database = new();

    public RateLimitingApiTests()
    {
        _database.CreateSchema();
    }

    // Test of de eerste drie requests worden toegestaan en de vierde een 429 met ProblemDetails krijgt.
    [Fact]
    public async Task RequestsAboveLimit_Return429WithProblemDetails()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();

        await ExhaustLimitAsync(client, key);
        using var response = await SendAsync(client, Clients, key);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(429, problem.Status);
        Assert.Equal("Too Many Requests", problem.Title);
        Assert.Equal("The request was rejected due to rate limiting. Please try again later.", problem.Detail);
        Assert.Equal(Clients, problem.Instance);
        // Controleer de Retry-After-header wanneer deze beschikbaar is.
        if (response.Headers.TryGetValues("Retry-After", out var values))
        {
            Assert.True(int.TryParse(Assert.Single(values), out var seconds));
            Assert.True(seconds > 0);
        }
    }

    // Test of de limiet van het ene endpoint geen invloed heeft op een ander endpoint.
    [Fact]
    public async Task DifferentEndpoints_HaveSeparateLimits()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();
        await ExhaustLimitAsync(client, key);
        await AssertStatusAsync(client, Clients, key, HttpStatusCode.TooManyRequests);

        await AssertStatusAsync(client, "/api/v2/orders", key, HttpStatusCode.OK);
        await AssertStatusAsync(client, Clients + "/test", key, HttpStatusCode.OK);
    }

    // Test of meerdere API-keys van hetzelfde account een eigen teller hebben.
    [Fact]
    public async Task DifferentKeysForSameAccount_HaveSeparateLimits()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var account = await _database.CreateAccount();
        var first = await CreateKeyAsync(account.AccountId);
        var second = await CreateKeyAsync(account.AccountId);
        await ExhaustLimitAsync(client, first);
        await AssertStatusAsync(client, Clients, first, HttpStatusCode.TooManyRequests);

        await ExhaustLimitAsync(client, second);
        await AssertStatusAsync(client, Clients, second, HttpStatusCode.TooManyRequests);
    }

    // Test of GET en POST naar hetzelfde routepatroon afzonderlijke limieten hebben.
    [Fact]
    public async Task DifferentHttpMethods_HaveSeparateLimits()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();
        await ExhaustLimitAsync(client, key);
        await AssertStatusAsync(client, Clients, key, HttpStatusCode.TooManyRequests);

        for (int i = 0; i < 3; i++)
        {
            using var response = await SendAsync(client, Clients, key, HttpMethod.Post, ValidClient());
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
        using var blocked = await SendAsync(client, Clients, key, HttpMethod.Post, ValidClient());
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        // De afgewezen POST mag geen nieuwe client in de database hebben opgeslagen.
        var result = await ClientAcces.ForLegacyDatabase().GetAll();
        Assert.Equal(3, result.TotalItems);
    }

    // Test of verschillende client-ID's binnen hetzelfde routepatroon onder dezelfde limiet vallen.
    [Fact]
    public async Task DifferentResourceIds_ShareRouteLimit()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();
        var ids = new List<int>();
        for (int i = 0; i < 4; i++)
            ids.Add((await ClientAcces.ForLegacyDatabase().Create(ValidClient())).ID);

        foreach (var id in ids.Take(3))
            await AssertStatusAsync(client, $"{Clients}/{id}", key, HttpStatusCode.OK);
        await AssertStatusAsync(client, $"{Clients}/{ids[3]}", key, HttpStatusCode.TooManyRequests);
        await AssertStatusAsync(client, Clients, key, HttpStatusCode.OK);
    }

    // Test of andere queryparameters geen nieuwe teller aanmaken.
    [Fact]
    public async Task DifferentQueryParameters_ShareRouteLimit()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();
        await AssertStatusAsync(client, Clients + "?page=1&size=20", key, HttpStatusCode.OK);
        await AssertStatusAsync(client, Clients + "?page=2&size=20", key, HttpStatusCode.OK);
        await AssertStatusAsync(client, Clients + "?page=3&size=20&sort=desc", key, HttpStatusCode.OK);

        await AssertStatusAsync(client, Clients + "?page=4&size=20", key, HttpStatusCode.TooManyRequests);
    }

    // Test of ontbrekende en ongeldige API-keys nog steeds een 401 krijgen, ook na meerdere requests.
    [Theory]
    [InlineData(null)]
    [InlineData("invalid-rate-limit-key")]
    public async Task InvalidAuthentication_StillReturns401(string? key)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        for (int i = 0; i < 5; i++)
            await AssertStatusAsync(client, Clients, key, HttpStatusCode.Unauthorized);

        var validKey = await CreateKeyAsync();
        await ExhaustLimitAsync(client, validKey);
    }

    // Test of requests zonder endpointrechten een 403 krijgen en geen permits verbruiken.
    [Fact]
    public async Task MissingPermission_Returns403WithoutConsumingPermits()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync(grantPermissions: false);
        for (int i = 0; i < 5; i++)
            await AssertStatusAsync(client, Clients, key, HttpStatusCode.Forbidden);

        var userId = await UserAcces.GetUserId(key, _database.Path);
        Assert.NotNull(userId);
        await UserEndpointPermissionAcces.Grant(userId.Value, "clients", "get", _database.Path);
        await ExhaustLimitAsync(client, key);
        await AssertStatusAsync(client, Clients, key, HttpStatusCode.TooManyRequests);
    }

    // Test of het openbare health-endpoint bereikbaar blijft als de API-key zijn limiet heeft bereikt.
    [Fact]
    public async Task HealthEndpoint_RemainsAvailableWithAndWithoutApiKey()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();
        await ExhaustLimitAsync(client, key);
        for (int i = 0; i < 5; i++)
        {
            await AssertStatusAsync(client, "/api/v2/health", key, HttpStatusCode.OK);
            await AssertStatusAsync(client, "/api/v2/health", null, HttpStatusCode.OK);
        }
        await AssertStatusAsync(client, Clients, key, HttpStatusCode.TooManyRequests);
    }

    // Test of de ingestelde limiet wordt gebruikt in plaats van de standaardwaarde.
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public async Task ConfiguredPermitLimit_IsApplied(int permits)
    {
        using var factory = CreateFactory(permits);
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();
        for (int i = 0; i < permits; i++)
            await AssertStatusAsync(client, Clients, key, HttpStatusCode.OK);
        await AssertStatusAsync(client, Clients, key, HttpStatusCode.TooManyRequests);
    }

    // Test of gelijktijdige requests samen niet meer permits krijgen dan de ingestelde limiet.
    [Fact]
    public async Task ConcurrentRequests_DoNotExceedPermitLimit()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();
        var statuses = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            using var response = await SendAsync(client, Clients, key);
            return response.StatusCode;
        }));

        Assert.Equal(3, statuses.Count(status => status == HttpStatusCode.OK));
        Assert.Equal(5, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
    }

    // Test of requests opnieuw worden toegestaan nadat het Sliding Window permits heeft vrijgegeven.
    [Fact]
    public async Task ExpiredWindow_AllowsRequestsAgain()
    {
        using var factory = CreateFactory(permits: 1, windowSeconds: 4, segments: 2);
        using var client = factory.CreateClient();
        var key = await CreateKeyAsync();
        await AssertStatusAsync(client, Clients, key, HttpStatusCode.OK);
        await AssertStatusAsync(client, Clients, key, HttpStatusCode.TooManyRequests);

        // Poll met een maximale wachttijd, zodat de test niet afhangt van een exacte timergrens.
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < TimeSpan.FromSeconds(15))
        {
            await Task.Delay(100);
            using var response = await SendAsync(client, Clients, key);
            if (response.StatusCode == HttpStatusCode.OK)
                return;
            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
        Assert.Fail("Binnen 15 seconden is geen nieuw permit beschikbaar gekomen.");
    }

    private static async Task ExhaustLimitAsync(HttpClient client, string key)
    {
        for (int i = 0; i < 3; i++)
            await AssertStatusAsync(client, Clients, key, HttpStatusCode.OK);
    }

    private static async Task AssertStatusAsync(HttpClient client, string path, string? key, HttpStatusCode expected)
    {
        using var response = await SendAsync(client, path, key);
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string? key,
        HttpMethod? method = null, ClientModel? body = null)
    {
        using var request = new HttpRequestMessage(method ?? HttpMethod.Get, path);
        if (key is not null)
            request.Headers.Add("X-API-KEY", key);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private async Task<string> CreateKeyAsync(int? accountId = null, bool grantPermissions = true)
    {
        accountId ??= (await _database.CreateAccount()).AccountId;
        var key = await UserAcces.Create("Rate limiting test", accountId.Value, _database.Path);
        if (grantPermissions)
        {
            var userId = await UserAcces.GetUserId(key, _database.Path);
            Assert.NotNull(userId);
            await UserEndpointPermissionAcces.Grant(userId.Value, "clients", "get", _database.Path);
            await UserEndpointPermissionAcces.Grant(userId.Value, "clients", "post", _database.Path);
            await UserEndpointPermissionAcces.Grant(userId.Value, "orders", "get", _database.Path);
        }
        return key;
    }

    private static ClientModel ValidClient() => new()
    {
        Name = $"Rate limit test {Guid.NewGuid():N}",
        Address = "Teststraat 10",
        City = "Rotterdam",
        Zip_Code = "3011 AA",
        Province = "Zuid-Holland",
        Country = "Netherlands",
        Contact_Name = "Test Persoon",
        Contact_Phone = "0612345678",
        Contact_Email = "test@example.com"
    };

    private static WebApplicationFactory<Program> CreateFactory(int permits = 3, int windowSeconds = 3600, int segments = 6)
        => new RateLimitTestFactory(permits, windowSeconds, segments);

    public void Dispose() => _database.Dispose();

    private sealed class RateLimitTestFactory(int permits, int windowSeconds, int segments)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:PermitLimit"] = permits.ToString(),
                ["RateLimiting:WindowSeconds"] = windowSeconds.ToString(),
                ["RateLimiting:SegmentsPerWindow"] = segments.ToString(),
                ["Performance:DiscordWebhookUrl"] = "",
                ["Performance:ThresholdMs"] = "100000"
            }));
            // Houd logging buiten deze tests, zodat er geen echte logbestanden of Discord-notificaties ontstaan.
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPerformanceLogService>();
                services.AddSingleton<IPerformanceLogService>(new NoOpPerformanceLog());
                services.RemoveAll<IAccessLogService>();
                services.AddSingleton<IAccessLogService>(new NoOpAccessLog());
                services.RemoveAll<ClientAcces>();
                services.AddScoped(_ => ClientAcces.ForLegacyDatabase());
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
