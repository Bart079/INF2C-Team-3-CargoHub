using System.Text.Json;

public sealed class AccessLogServiceTests : IDisposable
{
    private readonly string _logDirectory = Path.Combine(
        Path.GetTempPath(),
        Guid.NewGuid().ToString());

    private AccessLogService CreateService() =>
        new(_logDirectory);

    [Fact]
    public async Task LogAsync_WritesExpectedDailyJsonLines()
    {
        var service = CreateService();
        var entry = new AccessLogEntryModel
        {
            Endpoint = "/example/id",
            Account = 42,
            Role = "admin",
            Timestamp = new DateTimeOffset(
                2026, 11, 10, 14, 30, 0, TimeSpan.Zero)
        };

        await service.LogAsync(entry);

        string path = Path.Combine(_logDirectory, "access-10-11-2026.log");
        Assert.True(File.Exists(path));
        using var document = JsonDocument.Parse(
            await File.ReadAllTextAsync(path));
        var properties = document.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name)
            .ToArray();

        Assert.Equal(
            new[] { "account", "endpoint", "role", "timestamp" },
            properties);
        Assert.Equal(
            "/example/id",
            document.RootElement.GetProperty("endpoint").GetString());
        Assert.Equal(
            42,
            document.RootElement.GetProperty("account").GetInt32());
        Assert.Equal(
            "admin",
            document.RootElement.GetProperty("role").GetString());
        Assert.Equal(
            entry.Timestamp,
            document.RootElement.GetProperty("timestamp").GetDateTimeOffset());
    }

    [Fact]
    public async Task GetAuditEntriesAsync_IncludesAllAccountsAndPeriodBoundaries()
    {
        var service = CreateService();
        var from = new DateTimeOffset(
            2026, 11, 10, 14, 30, 0, TimeSpan.Zero);
        var to = from.AddHours(1);

        await service.LogAsync(CreateEntry("/items", 42, from));
        await service.LogAsync(CreateEntry("/items", 42, to));
        await service.LogAsync(CreateEntry("/clients", 42, from.AddMinutes(-1)));
        await service.LogAsync(CreateEntry("/items", 7, from));

        var entries = await service.GetAuditEntriesAsync(from, to);

        Assert.Equal(3, entries.Count);
        Assert.All(entries, entry =>
            Assert.InRange(entry.Timestamp, from, to));
        Assert.Equal(
            new[] { 42, 7, 42 },
            entries.Select(entry => entry.Account));
    }

    private static AccessLogEntryModel CreateEntry(
        string endpoint,
        int account,
        DateTimeOffset timestamp) =>
        new()
        {
            Endpoint = endpoint,
            Account = account,
            Role = "admin",
            Timestamp = timestamp
        };

    public void Dispose()
    {
        if (Directory.Exists(_logDirectory))
        {
            Directory.Delete(_logDirectory, recursive: true);
        }
    }
}
