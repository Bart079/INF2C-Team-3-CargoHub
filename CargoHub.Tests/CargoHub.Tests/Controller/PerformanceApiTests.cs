using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

public class PerformanceApiTests : IDisposable
{
    private readonly string _logDirectory;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public PerformanceApiTests()
    {
        _logDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        _factory = new WebApplicationFactory<Program>();

        _client = _factory
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");

                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Performance:LogDirectory"] =
                                _logDirectory
                        });
                });
            })
            .CreateClient();
    }

    // Test of een succesvolle health-check request correct wordt gelogd
    [Fact]
    public async Task HealthRequest_CreatesPerformanceLog()
    {
        using var response =
            await _client.GetAsync("/api/v2/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var entries = await WaitForEntriesAsync(1);
        var entry = Assert.Single(entries);

        Assert.Equal("/api/v2/health", entry.Endpoint);
        Assert.True(entry.DurationMs > 0);
        Assert.NotEqual(default(DateTimeOffset), entry.Timestamp);
    }

    // Test of een niet-geautoriseerde request correct wordt gelogd
    [Fact]
    public async Task UnauthorizedRequest_CreatesPerformanceLog()
    {
        using var response =
            await _client.GetAsync("/api/v2/clients");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        var entries = await WaitForEntriesAsync(1);
        var entry = Assert.Single(entries);

        Assert.Equal("/api/v2/clients", entry.Endpoint);
        Assert.True(entry.DurationMs > 0);
    }

    // Test of een request met querystring correct wordt gelogd
    [Fact]
    public async Task RequestWithQueryString_OnlyLogsEndpoint()
    {
        using var response = await _client.GetAsync(
            "/api/v2/health?example=test");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var entries = await WaitForEntriesAsync(1);
        var entry = Assert.Single(entries);

        Assert.Equal("/api/v2/health", entry.Endpoint);
        Assert.DoesNotContain("example", entry.Endpoint);
    }

    // Test of meerdere gelijktijdige requests correct worden gelogd
    [Fact]
    public async Task ConcurrentRequests_AllRequestsAreLogged()
    {
        var tasks = Enumerable.Range(1, 20)
            .Select(_ => _client.GetAsync("/api/v2/health"));

        var responses = await Task.WhenAll(tasks);

        try
        {
            Assert.All(responses, response =>
            {
                Assert.Equal(
                    HttpStatusCode.OK,
                    response.StatusCode);
            });

            var entries = await WaitForEntriesAsync(20);

            Assert.Equal(20, entries.Count);

            Assert.All(entries, entry =>
            {
                Assert.Equal(
                    "/api/v2/health",
                    entry.Endpoint);

                Assert.True(entry.DurationMs > 0);
            });
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }
    
    // Wacht tot het logbestand de verwachte hoeveelheid entries bevat, of faal na 5 seconden
    private async Task<List<PerformanceLogEntry>>
        WaitForEntriesAsync(int expectedCount)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);

        var entries = new List<PerformanceLogEntry>();

        while (DateTime.UtcNow < deadline)
        {
            entries.Clear();

            if (Directory.Exists(_logDirectory))
            {
                foreach (string file in Directory.GetFiles(
                    _logDirectory, "*.log"))
                {
                    using var stream = new FileStream(
                        file,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite);

                    using var reader = new StreamReader(stream);

                    string content =
                        await reader.ReadToEndAsync();

                    string[] lines = content.Split('\n');

                    // Alleen volledig geschreven regels lezen.
                    foreach (string line in lines.SkipLast(1))
                    {
                        if (string.IsNullOrWhiteSpace(line))
                        {
                            continue;
                        }

                        var entry = JsonSerializer
                            .Deserialize<PerformanceLogEntry>(
                                line);

                        Assert.NotNull(entry);

                        entries.Add(entry!);
                    }
                }
            }

            if (entries.Count >= expectedCount)
            {
                return entries;
            }

            await Task.Delay(50);
        }

        Assert.True(
            entries.Count >= expectedCount,
            $"Expected {expectedCount} log entries, " +
            $"but found {entries.Count}.");

        return entries;
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();

        if (Directory.Exists(_logDirectory))
        {
            Directory.Delete(
                _logDirectory,
                recursive: true);
        }
    }
}