using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Project.DataAccess;
using Project.Encryption;

public sealed class AccessAuditsApiTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();
    private readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));
    private readonly string _logDirectory = Path.Combine(
        Path.GetTempPath(),
        Guid.NewGuid().ToString());
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly int _accountId;
    private readonly string _apiKey;

    public AccessAuditsApiTests()
    {
        _database.CreateSchema();
        var account = _accountacces.Create(new AccountModel
        {
            Role = "admin",
            Naam = "Audit account",
            Email = $"audit-{Guid.NewGuid():N}@example.com"
        }).GetAwaiter().GetResult();
        _accountId = account.AccountId;
        _apiKey = UserAcces.Create("Audit API", _accountId)
            .GetAwaiter()
            .GetResult();

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["AccessLog:LogDirectory"] = _logDirectory
                        });
                });
            });

        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-API-KEY", _apiKey);
    }

    [Fact]
    public async Task AuditRequest_ReturnsEntriesAcrossAccountsAndWritesAuditIdentity()
    {
        int userId = (await UserAcces.GetUserId(_apiKey))!.Value;
        await UserEndpointPermissionAcces.Grant(
            userId, "access_audits", "get");

        var accessLogService = new AccessLogService(_logDirectory);
        var from = new DateTimeOffset(
            2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var to = new DateTimeOffset(
            2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

        await accessLogService.LogAsync(new AccessLogEntryModel
        {
            Endpoint = "/api/v2/items",
            Account = _accountId,
            Role = "admin",
            Timestamp = from.AddDays(1)
        });
        await accessLogService.LogAsync(new AccessLogEntryModel
        {
            Endpoint = "/api/v2/items",
            Account = _accountId,
            Role = "admin",
            Timestamp = from.AddDays(2)
        });
        await accessLogService.LogAsync(new AccessLogEntryModel
        {
            Endpoint = "/api/v2/clients",
            Account = _accountId + 1,
            Role = "user",
            Timestamp = from.AddDays(1)
        });

        string url =
            $"/api/v2/access/audits?from={Uri.EscapeDataString(from.ToString("O"))}" +
            $"&to={Uri.EscapeDataString(to.ToString("O"))}";
        using var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entries =
            await response.Content.ReadFromJsonAsync<List<AccessLogEntryModel>>();
        Assert.NotNull(entries);
        Assert.Equal(3, entries.Count);
        Assert.Equal(
            new[] { _accountId, _accountId + 1, _accountId },
            entries.Select(entry => entry.Account));

        var auditEntries = await WaitForAuditEntriesAsync(1);
        var auditEntry = Assert.Single(
            auditEntries,
            entry => entry.Endpoint == "/api/v2/access/audits");

        Assert.Equal(_accountId, auditEntry.Account);
        Assert.Equal("admin", auditEntry.Role);
    }

    [Fact]
    public async Task UnauthorizedRequests_AreLoggedWithUnauthorizedIdentity()
    {
        using var client = _factory.CreateClient();
        using var missingKeyResponse =
            await client.GetAsync("/api/v2/clients");
        using var invalidKeyRequest =
            new HttpRequestMessage(HttpMethod.Get, "/api/v2/items");
        invalidKeyRequest.Headers.Add("X-API-KEY", "invalid-key");
        using var invalidKeyResponse =
            await client.SendAsync(invalidKeyRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, missingKeyResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, invalidKeyResponse.StatusCode);

        var unauthorizedEntries = await WaitForAuditEntriesAsync(2);

        Assert.Equal(2, unauthorizedEntries.Count);
        Assert.All(unauthorizedEntries, entry =>
        {
            Assert.Equal(-1, entry!.Account);
            Assert.Equal("unauthorized", entry.Role);
        });
    }

    [Fact]
    public async Task AuditRequest_WithoutEndpointPermission_ReturnsForbidden()
    {
        using var response = await _client.GetAsync(
            "/api/v2/access/audits?from=2026-11-01T00:00:00Z&to=2026-11-30T23:59:59Z");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var entries = await WaitForAuditEntriesAsync(1);
        var entry = Assert.Single(
            entries,
            item => item.Endpoint == "/api/v2/access/audits");

        Assert.Equal(_accountId, entry.Account);
        Assert.Equal("admin", entry.Role);
    }

    [Fact]
    public async Task AuditRequest_WithoutPeriod_ReturnsBadRequest()
    {
        int userId = (await UserAcces.GetUserId(_apiKey))!.Value;
        await UserEndpointPermissionAcces.Grant(
            userId, "access_audits", "get");

        using var response = await _client.GetAsync("/api/v2/access/audits");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await WaitForAuditEntriesAsync(1);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _database.Dispose();

        if (Directory.Exists(_logDirectory))
        {
            Directory.Delete(_logDirectory, recursive: true);
        }
    }

    private async Task<List<AccessLogEntryModel>> WaitForAuditEntriesAsync(
        int expectedCount)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);

        while (DateTime.UtcNow < deadline)
        {
            var entries = new List<AccessLogEntryModel>();

            if (Directory.Exists(_logDirectory))
            {
                foreach (string filePath in Directory.GetFiles(
                    _logDirectory,
                    "access-*.log"))
                {
                    string content = await File.ReadAllTextAsync(filePath);
                    foreach (string line in content.Split('\n').SkipLast(1))
                    {
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            var entry = JsonSerializer
                                .Deserialize<AccessLogEntryModel>(line);
                            Assert.NotNull(entry);
                            entries.Add(entry!);
                        }
                    }
                }
            }

            if (entries.Count >= expectedCount)
            {
                return entries;
            }

            await Task.Delay(50);
        }

        Assert.Fail(
            $"Expected {expectedCount} audit entries to be written.");
        return [];
    }
}
