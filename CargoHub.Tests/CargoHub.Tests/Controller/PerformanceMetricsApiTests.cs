using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Project.DataAccess;
using Project.Encryption;
public class PerformanceMetricsApiTests : IDisposable
{
    private const string Route = "/api/v2/metrics/performance";
    private const string ValidQuery = "?from=2000-12-01&to=2000-12-05";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private readonly AccessTestDatabase _database = new();
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"cargohub-metrics-{Guid.NewGuid():N}");
    private readonly Channel<PerformanceLogEntry> _written = Channel.CreateUnbounded<PerformanceLogEntry>();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly PerformanceLogService _logs;
    private readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));

    public PerformanceMetricsApiTests()
    {
        _database.CreateSchema();
        _factory = new MetricsTestFactory(_directory, _written.Writer);
        _client = _factory.CreateClient();
        _logs = _factory.Services.GetRequiredService<PerformanceLogService>();
    }

    // Test of een request zonder API-key wordt afgewezen met 401.
    [Fact]
    public async Task MissingApiKey_ReturnsUnauthorized()
    {
        using var response = await GetAsync(Route + ValidQuery);

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "API key ontbreekt");
    }

    // Test of een onbekende API-key wordt afgewezen met 401.
    [Fact]
    public async Task InvalidApiKey_ReturnsUnauthorized()
    {
        using var response = await GetAsync(Route + ValidQuery, "invalid-api-key");

        await AssertProblemAsync(response, HttpStatusCode.Unauthorized, "Ongeldige API key");
    }

    // Test of alleen een admin de metrics mag ophalen, ook als andere rollen de GET-permission hebben.
    [Theory]
    [InlineData("user")]
    [InlineData("manager")]
    [InlineData("root")]
    public async Task NonAdminWithPermission_ReturnsForbidden(string role)
    {
        var key = await CreateKeyAsync(role, "get");
        using var response = await GetAsync(Route + ValidQuery, key);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "Geen toestemming voor deze accountrol");
    }

    // Test of een admin zonder de juiste GET-permission ook wordt afgewezen.
    [Theory]
    [InlineData(null)]
    [InlineData("post")]
    public async Task AdminWithoutGetPermission_ReturnsForbidden(string? action)
    {
        var key = await CreateKeyAsync("admin", action);
        using var response = await GetAsync(Route + ValidQuery, key);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "Geen toestemming voor dit endpoint");
    }

    // Test of twee API-keys van hetzelfde adminaccount hun eigen endpointrechten behouden.
    [Fact]
    public async Task AnotherKeyForSameAdmin_DoesNotInheritPermission()
    {
        var account = await CreateAccountAsync("admin");
        var allowed = await CreateKeyForAccountAsync(account.AccountId, "get");
        var denied = await CreateKeyForAccountAsync(account.AccountId, null);

        using var allowedResponse = await GetAsync(Route + ValidQuery, allowed);
        using var deniedResponse = await GetAsync(Route + ValidQuery, denied);

        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
        await AssertProblemAsync(deniedResponse, HttpStatusCode.Forbidden, "Geen toestemming voor dit endpoint");
    }

    // Test of een admin met de juiste rechten alleen de logs uit de gekozen periode terugkrijgt met de juiste berekening.
    [Fact]
    public async Task AdminWithPermission_ReturnsFilteredMetricsAndJsonFields()
    {
        var key = await CreateKeyAsync("admin", "get");
        await SeedAsync("/before", 100, new DateTimeOffset(2000, 11, 30, 23, 59, 59, TimeSpan.Zero));
        await SeedAsync("/last", 126, new DateTimeOffset(2000, 12, 5, 23, 59, 59, TimeSpan.Zero));
        await SeedAsync("/first", 100, new DateTimeOffset(2000, 12, 1, 0, 0, 0, TimeSpan.Zero));
        await SeedAsync("/boundary", 125, new DateTimeOffset(2000, 12, 3, 12, 0, 0, TimeSpan.Zero));
        await SeedAsync("/after", 100, new DateTimeOffset(2000, 12, 6, 0, 0, 0, TimeSpan.Zero));

        using var response = await GetAsync(Route + ValidQuery, key);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var result = json.RootElement;
        Assert.Equal("2000-12-01", result.GetProperty("from").GetString());
        Assert.Equal("2000-12-05", result.GetProperty("to").GetString());
        Assert.Equal(125d, result.GetProperty("threshold_ms").GetDouble());
        Assert.Equal(3, result.GetProperty("total_requests").GetInt32());
        Assert.Equal(2, result.GetProperty("requests_within_threshold").GetInt32());
        Assert.Equal(1, result.GetProperty("requests_above_threshold").GetInt32());
        Assert.Equal(66.67d, result.GetProperty("percentage_within_threshold").GetDouble());
        var requests = result.GetProperty("requests").EnumerateArray().ToArray();
        Assert.Equal(new[] { "/first", "/boundary", "/last" }, requests.Select(e => e.GetProperty("endpoint").GetString()).ToArray());
        Assert.Equal(new[] { 100d, 125d, 126d }, requests.Select(e => e.GetProperty("duration_ms").GetDouble()).ToArray());
        Assert.Equal(new DateTimeOffset(2000, 12, 1, 0, 0, 0, TimeSpan.Zero), requests[0].GetProperty("timestamp").GetDateTimeOffset());
    }

    // Test of een periode zonder logs een 200 met een lege lijst en een percentage van 0 teruggeeft.
    [Fact]
    public async Task EmptyPeriod_ReturnsZeroAndEmptyList()
    {
        var key = await CreateKeyAsync("admin", "get");
        using var response = await GetAsync(Route + ValidQuery, key);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<PerformanceMetricsResponse>();
        Assert.NotNull(result);
        Assert.Equal(0, result.TotalRequests);
        Assert.Equal(0, result.RequestsWithinThreshold);
        Assert.Equal(0, result.RequestsAboveThreshold);
        Assert.Equal(0d, result.PercentageWithinThreshold);
        Assert.Empty(result.Requests);
    }

    // Test of ontbrekende, verkeerd geformatteerde en onmogelijke datums een 400 met validatiefouten geven.
    [Theory]
    [InlineData("", "from", "to")]
    [InlineData("?to=2000-12-05", "from", null)]
    [InlineData("?from=2000-12-01", "to", null)]
    [InlineData("?from=01-12-2000&to=2000-12-05", "from", null)]
    [InlineData("?from=2000-02-30&to=2000-12-05", "from", null)]
    [InlineData("?from=2000-12-01&to=invalid", "to", null)]
    [InlineData("?from=2000-12-06&to=2000-12-05", "to", null)]
    public async Task InvalidDates_ReturnBadRequest(string query, string field, string? secondField)
    {
        var key = await CreateKeyAsync("admin", "get");
        using var response = await GetAsync(Route + query, key);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, json.RootElement.GetProperty("status").GetInt32());
        var errors = json.RootElement.GetProperty("errors");
        Assert.NotEmpty(errors.GetProperty(field).EnumerateArray().ToArray());
        if (secondField is not null)
            Assert.NotEmpty(errors.GetProperty(secondField).EnumerateArray().ToArray());
    }

    // Test of from en to op dezelfde datum mogen staan en alleen die dag wordt opgehaald.
    [Fact]
    public async Task SameDate_ReturnsOnlyThatDay()
    {
        var key = await CreateKeyAsync("admin", "get");
        await SeedAsync("/before", 100, new DateTimeOffset(2000, 12, 2, 12, 0, 0, TimeSpan.Zero));
        await SeedAsync("/selected", 126, new DateTimeOffset(2000, 12, 3, 12, 0, 0, TimeSpan.Zero));
        await SeedAsync("/after", 100, new DateTimeOffset(2000, 12, 4, 12, 0, 0, TimeSpan.Zero));
        using var response = await GetAsync(Route + "?from=2000-12-03&to=2000-12-03", key);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<PerformanceMetricsResponse>();
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalRequests);
        Assert.Equal(1, result.RequestsAboveThreshold);
        Assert.Equal(0d, result.PercentageWithinThreshold);
        Assert.Equal("/selected", Assert.Single(result.Requests).Endpoint);
    }

    // Test of een echt uitgevoerde HTTP-request daarna ook terug te vinden is via het metrics-endpoint.
    [Fact]
    public async Task HealthRequest_IsAvailableThroughMetricsEndpoint()
    {
        var key = await CreateKeyAsync("admin", "get");
        using var health = await _client.GetAsync("/api/v2/health").WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        var logged = await _written.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
        Assert.Equal("/api/v2/health", logged.Endpoint);
        string day = logged.Timestamp.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using var response = await GetAsync(Route + $"?from={day}&to={day}", key);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<PerformanceMetricsResponse>();
        Assert.NotNull(result);
        Assert.Equal(1, result.TotalRequests);
        var entry = Assert.Single(result.Requests);
        Assert.Equal(logged.Endpoint, entry.Endpoint);
        Assert.Equal(logged.DurationMs, entry.DurationMs);
        Assert.Equal(logged.Timestamp, entry.Timestamp);
    }

    private async Task<HttpResponseMessage> GetAsync(string url, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (key is not null) request.Headers.Add("X-API-KEY", key);
        var response = await _client.SendAsync(request).WaitAsync(Timeout);
        try
        {
            // Wacht ook op OnCompleted, zodat het logbestand klaar is voordat de test wordt opgeruimd.
            var logged = await _written.Reader.ReadAsync().AsTask().WaitAsync(Timeout);
            Assert.Equal(Route, logged.Endpoint);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private Task<AccountModel> CreateAccountAsync(string role)
        => _accountacces.Create(new AccountModel
        {
            Role = role, Naam = "Metrics test", Email = $"metrics-{Guid.NewGuid():N}@example.com"
        }, _database.Path);

    private async Task<string> CreateKeyAsync(string role, string? action)
        => await CreateKeyForAccountAsync((await CreateAccountAsync(role)).AccountId, action);

    private async Task<string> CreateKeyForAccountAsync(int accountId, string? action)
    {
        var key = await UserAcces.Create("Metrics test", accountId, _database.Path);
        if (action is not null)
        {
            var userId = await UserAcces.GetUserId(key, _database.Path);
            Assert.NotNull(userId);
            await UserEndpointPermissionAcces.Grant(userId.Value, "metrics", action, _database.Path);
        }
        return key;
    }

    private Task SeedAsync(string endpoint, double duration, DateTimeOffset timestamp)
        => _logs.LogAsync(new PerformanceLogEntry { Endpoint = endpoint, DurationMs = duration, Timestamp = timestamp });

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((int)status, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(detail, json.RootElement.GetProperty("detail").GetString());
        Assert.Equal(Route, json.RootElement.GetProperty("instance").GetString());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _database.Dispose();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    private sealed class MetricsTestFactory(string directory, ChannelWriter<PerformanceLogEntry> written)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Performance:LogDirectory"] = directory,
                ["Performance:ThresholdMs"] = "125",
                ["Performance:DiscordWebhookUrl"] = ""
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPerformanceLogService>();
                services.AddSingleton<IPerformanceLogService>(provider =>
                    new TrackingLogService(provider.GetRequiredService<PerformanceLogService>(), written));
            });
        }
    }

    // Gebruik de echte loggingservice; het signaal is alleen nodig om de test op de schrijfactie te laten wachten.
    private sealed class TrackingLogService(PerformanceLogService service, ChannelWriter<PerformanceLogEntry> written)
        : IPerformanceLogService
    {
        public async Task LogAsync(PerformanceLogEntry entry)
        {
            await service.LogAsync(entry);
            written.TryWrite(entry);
        }
    }
}
