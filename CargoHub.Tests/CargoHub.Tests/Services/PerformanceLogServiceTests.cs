using System.Text.Json;

public class PerformanceLogServiceTests : IDisposable
{
    private readonly string _logDirectory;
    private readonly PerformanceLogService _service;

    public PerformanceLogServiceTests()
    {
        _logDirectory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        _service = new PerformanceLogService(_logDirectory);
    }

    private static PerformanceLogEntry CreateEntry()
    {
        return new PerformanceLogEntry
        {
            Endpoint = "/api/v2/items",
            DurationMs = 120.5,
            Timestamp = new DateTimeOffset(
                2026, 12, 5, 13, 0, 0, TimeSpan.Zero)
        };
    }

    // Test of de logmap automatisch wordt aangemaakt
    [Fact]
    public async Task LogAsync_CreatesLogDirectory()
    {
        await _service.LogAsync(CreateEntry());

        Assert.True(Directory.Exists(_logDirectory));
    }

    // Test of het logbestand correct wordt aangemaakt
    [Fact]
    public async Task LogAsync_CreatesDailyLogFile()
    {
        await _service.LogAsync(CreateEntry());

        string path = Path.Combine(
            _logDirectory, "perf-05-12-2026.log");

        Assert.True(File.Exists(path));
    }

    // Test of de logregel correct wordt geschreven in JSON-formaat
    [Fact]
    public async Task LogAsync_WritesCorrectJsonFormat()
    {
        var entry = CreateEntry();

        await _service.LogAsync(entry);

        string path = Path.Combine(
            _logDirectory, "perf-05-12-2026.log");

        string json = await File.ReadAllTextAsync(path);

        using var document = JsonDocument.Parse(json);

        var root = document.RootElement;

        Assert.Equal(
            entry.Endpoint,
            root.GetProperty("endpoint").GetString());

        Assert.Equal(
            entry.DurationMs,
            root.GetProperty("duration_ms").GetDouble());

        Assert.Equal(
            entry.Timestamp,
            root.GetProperty("timestamp").GetDateTimeOffset());
    }

    // Test of meerdere logregels correct worden toegevoegd aan hetzelfde logbestand
    [Fact]
    public async Task LogAsync_MultipleEntries_AppendsToFile()
    {
        await _service.LogAsync(CreateEntry());
        await _service.LogAsync(CreateEntry());
        await _service.LogAsync(CreateEntry());

        string path = Path.Combine(
            _logDirectory, "perf-05-12-2026.log");

        string[] lines = await File.ReadAllLinesAsync(path);

        Assert.Equal(3, lines.Length);
    }

    // Test of logs van verschillende dagen in aparte bestanden terechtkomen.
    [Fact]
    public async Task LogAsync_DifferentDates_CreatesSeparateFiles()
    {
        var firstEntry = CreateEntry();
        var secondEntry = CreateEntry();

        secondEntry.Timestamp =
            firstEntry.Timestamp.AddDays(1);

        await _service.LogAsync(firstEntry);
        await _service.LogAsync(secondEntry);

        Assert.True(File.Exists(Path.Combine(
            _logDirectory, "perf-05-12-2026.log")));

        Assert.True(File.Exists(Path.Combine(
            _logDirectory, "perf-06-12-2026.log")));

        Assert.Equal(
            2,
            Directory.GetFiles(_logDirectory, "*.log").Length);
    }

    // Test of meerdere gelijktijdige logaanvragen correct worden verwerkt zonder dat het logbestand corrupt raakt
    [Fact]
    public async Task LogAsync_ConcurrentEntries_WritesAllEntries()
    {
        var tasks = Enumerable.Range(1, 100)
            .Select(i =>
            {
                var entry = CreateEntry();
                entry.Endpoint = $"/api/v2/items/{i}";

                return _service.LogAsync(entry);
            });

        await Task.WhenAll(tasks);

        string path = Path.Combine(
            _logDirectory, "perf-05-12-2026.log");

        string[] lines = await File.ReadAllLinesAsync(path);

        Assert.Equal(100, lines.Length);

        var endpoints = new List<string>();

        foreach (string line in lines)
        {
            using var document = JsonDocument.Parse(line);

            endpoints.Add(document.RootElement
                .GetProperty("endpoint").GetString()!);
        }

        Assert.Equal(100, endpoints.Distinct().Count());

        for (int i = 1; i <= 100; i++)
        {
            Assert.Contains($"/api/v2/items/{i}", endpoints);
        }
    }

    // Test of een nieuwe instantie van de service de bestaande logregels behoudt.
    [Fact]
    public async Task LogAsync_ServiceRestart_PreservesExistingLogs()
    {
        await _service.LogAsync(CreateEntry());

        var restartedService =
            new PerformanceLogService(_logDirectory);

        await restartedService.LogAsync(CreateEntry());

        string path = Path.Combine(
            _logDirectory, "perf-05-12-2026.log");

        string[] lines = await File.ReadAllLinesAsync(path);

        Assert.Equal(2, lines.Length);
    }

    public void Dispose()
    {
        if (Directory.Exists(_logDirectory))
        {
            Directory.Delete(_logDirectory, recursive: true);
        }
    }
}