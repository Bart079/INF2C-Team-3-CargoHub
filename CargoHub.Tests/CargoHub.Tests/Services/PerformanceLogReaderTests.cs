using System.Text.Json;
using Microsoft.Extensions.Options;

public class PerformanceLogReaderTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 5);
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"cargohub-reader-{Guid.NewGuid():N}");
    private readonly PerformanceLogService _service;

    public PerformanceLogReaderTests()
    {
        _service = new PerformanceLogService(_directory);
    }

    // Test of de begin- en einddatum allebei meetellen, ook om middernacht en aan het einde van de dag.
    [Fact]
    public async Task ReadAsync_IncludesBothDateBoundaries()
    {
        var start = AtMidnight(Day);
        await WriteAsync("before", start.AddTicks(-1));
        await WriteAsync("start", start);
        await WriteAsync("end", start.AddDays(2).AddTicks(-1));
        await WriteAsync("after", start.AddDays(2));

        var entries = await _service.ReadAsync(Day, Day.AddDays(1));

        Assert.Equal(new[] { "/start", "/end" }, entries.Select(e => e.Endpoint).ToArray());
    }

    // Test of alleen requests van de gekozen dag worden teruggegeven als from en to gelijk zijn.
    [Fact]
    public async Task ReadAsync_SameDate_ReturnsOnlyThatDay()
    {
        await WriteAsync("before", AtMidnight(Day.AddDays(-1)));
        await WriteAsync("today", AtMidnight(Day));
        await WriteAsync("after", AtMidnight(Day.AddDays(1)));

        var entry = Assert.Single(await _service.ReadAsync(Day, Day));
        Assert.Equal("/today", entry.Endpoint);
    }

    // Test of de UTC-datum wordt gebruikt als de timestamp een andere tijdzone heeft.
    [Fact]
    public async Task ReadAsync_UsesUtcDate()
    {
        var timestamp = new DateTimeOffset(2026, 12, 6, 0, 30, 0, TimeSpan.FromHours(1));
        await WriteAsync("utc", timestamp);

        Assert.True(File.Exists(Path.Combine(_directory, "perf-05-12-2026.log")));
        var entry = Assert.Single(await _service.ReadAsync(Day, Day));
        Assert.Equal(timestamp, entry.Timestamp);
        Assert.Empty(await _service.ReadAsync(Day.AddDays(1), Day.AddDays(1)));
    }

    // Test of de requests op tijdstip worden gesorteerd, ook als ze niet in die volgorde zijn opgeslagen.
    [Fact]
    public async Task ReadAsync_SortsRequestsByTimestamp()
    {
        await WriteAsync("third", AtMidnight(Day.AddDays(1)));
        await WriteAsync("second", AtMidnight(Day).AddHours(12));
        await WriteAsync("first", AtMidnight(Day));

        var entries = await _service.ReadAsync(Day, Day.AddDays(1));

        Assert.Equal(new[] { "/first", "/second", "/third" }, entries.Select(e => e.Endpoint).ToArray());
    }

    // Test of een ontbrekende logmap gewoon een lege lijst teruggeeft.
    [Fact]
    public async Task ReadAsync_MissingDirectory_ReturnsEmptyList()
    {
        Assert.False(Directory.Exists(_directory));
        Assert.Empty(await _service.ReadAsync(Day, Day));
    }

    // Test of ontbrekende dagen en bestanden met een andere naam geen problemen geven.
    [Fact]
    public async Task ReadAsync_MissingDaysAndUnrelatedFiles_AreIgnored()
    {
        await WriteAsync("first", AtMidnight(Day));
        await WriteAsync("last", AtMidnight(Day.AddDays(2)));
        await File.WriteAllTextAsync(Path.Combine(_directory, "perf-ongeldig.log"), "not json");
        await File.WriteAllTextAsync(Path.Combine(_directory, "other.log"), "not json");
        await File.WriteAllTextAsync(Path.Combine(_directory, "perf-04-12-2026.log"), "not json");

        var entries = await _service.ReadAsync(Day, Day.AddDays(2));

        Assert.Equal(new[] { "/first", "/last" }, entries.Select(e => e.Endpoint).ToArray());
    }

    // Test of lege regels worden overgeslagen en de datum van de logregel zelf ook wordt gecontroleerd.
    [Fact]
    public async Task ReadAsync_SkipsBlankLinesAndEntriesOutsideRange()
    {
        await WriteAsync("inside", AtMidnight(Day));
        var outside = new PerformanceLogEntry
        {
            Endpoint = "/outside", DurationMs = 10, Timestamp = AtMidnight(Day.AddDays(1))
        };
        await File.AppendAllTextAsync(Path.Combine(_directory, "perf-05-12-2026.log"),
            Environment.NewLine + JsonSerializer.Serialize(outside) + Environment.NewLine);

        Assert.Equal("/inside", Assert.Single(await _service.ReadAsync(Day, Day)).Endpoint);
    }

    // Test of een ongeldige datumvolgorde wordt geweigerd door de logreader.
    [Fact]
    public async Task ReadAsync_ReversedDates_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.ReadAsync(Day.AddDays(1), Day));
    }

    // Test of een kapotte JSON-regel een fout geeft en niet stilletjes uit de berekening verdwijnt.
    [Fact]
    public async Task ReadAsync_MalformedJson_Throws()
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(Path.Combine(_directory, "perf-05-12-2026.log"), "{broken");

        await Assert.ThrowsAnyAsync<JsonException>(() => _service.ReadAsync(Day, Day));
    }

    // Test of een logregel met een negatieve verwerkingstijd wordt afgekeurd.
    [Fact]
    public async Task ReadAsync_InvalidEntry_Throws()
    {
        await WriteAsync("invalid", AtMidnight(Day), -1);

        await Assert.ThrowsAsync<InvalidDataException>(() => _service.ReadAsync(Day, Day));
    }

    // Test of lezen en schrijven tegelijk kan zonder kapotte of dubbele logregels.
    [Fact]
    public async Task ReadAsync_ConcurrentWrites_ReturnsCompleteEntries()
    {
        await WriteAsync("initial", AtMidnight(Day));
        var writes = Enumerable.Range(1, 50).Select(i =>
            WriteAsync($"request-{i}", AtMidnight(Day).AddSeconds(i))).ToArray();
        var reads = Enumerable.Range(0, 10).Select(_ => _service.ReadAsync(Day, Day)).ToArray();

        await Task.WhenAll(writes.Concat(reads.Cast<Task>()));
        foreach (var read in reads)
        {
            var snapshot = await read;
            Assert.InRange(snapshot.Count, 1, 51);
            Assert.Equal(snapshot.Count, snapshot.Select(e => e.Endpoint).Distinct().Count());
            Assert.All(snapshot, e => Assert.Equal(10d, e.DurationMs));
        }

        var entries = await _service.ReadAsync(Day, Day);
        Assert.Equal(51, entries.Count);
        Assert.Equal(51, entries.Select(e => e.Endpoint).Distinct().Count());
        for (int i = 1; i <= 50; i++)
            Assert.Contains(entries, e => e.Endpoint == $"/request-{i}");
    }

    // Test of eerder opgeslagen logs na een nieuwe service-instantie nog gebruikt worden voor de berekening.
    [Fact]
    public async Task MetricsService_ReadsPersistedLogsAfterServiceRestart()
    {
        await WriteAsync("fast", AtMidnight(Day), 100);
        await WriteAsync("slow", AtMidnight(Day).AddSeconds(1), 400);
        var restarted = new PerformanceLogService(_directory);
        var metrics = new PerformanceMetricsService(restarted, Options.Create(new PerformanceOptions()));

        var result = await metrics.GetAsync(Day, Day);

        Assert.Equal(2, result.TotalRequests);
        Assert.Equal(50d, result.PercentageWithinThreshold);
    }

    // Test of het lezen stopt als de cancellation token al is geannuleerd.
    [Fact]
    public async Task ReadAsync_CancelledToken_Throws()
    {
        await WriteAsync("entry", AtMidnight(Day));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.ReadAsync(Day, Day, cancellation.Token));
    }

    private static DateTimeOffset AtMidnight(DateOnly day)
        => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private Task WriteAsync(string endpoint, DateTimeOffset timestamp, double duration = 10)
        => _service.LogAsync(new PerformanceLogEntry
        {
            Endpoint = "/" + endpoint, Timestamp = timestamp, DurationMs = duration
        });

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
