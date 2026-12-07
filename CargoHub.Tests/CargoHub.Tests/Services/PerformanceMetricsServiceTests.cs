using Microsoft.Extensions.Options;

public class PerformanceMetricsServiceTests
{
    private static readonly DateOnly From = new(2026, 12, 1);
    private static readonly DateOnly To = new(2026, 12, 5);

    // Test of requests op en onder de grenswaarde meetellen als snelle requests.
    [Fact]
    public async Task GetAsync_CountsRequestsAndCalculatesPercentage()
    {
        var entries = Entries(100, 300, 301);
        var service = CreateService(entries);

        var result = await service.GetAsync(From, To);

        Assert.Equal(From, result.From);
        Assert.Equal(To, result.To);
        Assert.Equal(300d, result.ThresholdMs);
        Assert.Equal(3, result.TotalRequests);
        Assert.Equal(2, result.RequestsWithinThreshold);
        Assert.Equal(1, result.RequestsAboveThreshold);
        Assert.Equal(66.67d, result.PercentageWithinThreshold);
        Assert.Equal(entries, result.Requests.ToArray());
    }

    // Test of de berekening de aangepaste grenswaarde gebruikt in plaats van altijd 300 ms.
    [Fact]
    public async Task GetAsync_UsesConfiguredThreshold()
    {
        var service = CreateService(Entries(100, 125, 126), 125);

        var result = await service.GetAsync(From, To);

        Assert.Equal(125d, result.ThresholdMs);
        Assert.Equal(2, result.RequestsWithinThreshold);
        Assert.Equal(1, result.RequestsAboveThreshold);
        Assert.Equal(66.67d, result.PercentageWithinThreshold);
    }

    // Test of het percentage klopt als alle requests snel of juist allemaal traag zijn.
    [Theory]
    [InlineData(100, 100)]
    [InlineData(300, 100)]
    [InlineData(301, 0)]
    public async Task GetAsync_AllRequestsWithinOrAboveThreshold(double duration, double percentage)
    {
        var result = await CreateService(Entries(duration, duration)).GetAsync(From, To);

        Assert.Equal(percentage, result.PercentageWithinThreshold);
        Assert.Equal(percentage == 100 ? 2 : 0, result.RequestsWithinThreshold);
        Assert.Equal(percentage == 0 ? 2 : 0, result.RequestsAboveThreshold);
    }

    // Test of een periode zonder requests lege resultaten geeft zonder te delen door nul.
    [Fact]
    public async Task GetAsync_NoRequests_ReturnsZeroAndEmptyList()
    {
        var result = await CreateService(Entries()).GetAsync(From, To);

        Assert.Equal(0, result.TotalRequests);
        Assert.Equal(0, result.RequestsWithinThreshold);
        Assert.Equal(0, result.RequestsAboveThreshold);
        Assert.Equal(0d, result.PercentageWithinThreshold);
        Assert.Empty(result.Requests);
    }

    // Test of een einddatum voor de begindatum wordt geweigerd voordat de logs worden opgehaald.
    [Fact]
    public async Task GetAsync_ReversedDates_ThrowsWithoutReadingLogs()
    {
        var reader = new FakeReader(Entries());
        var service = new PerformanceMetricsService(reader, Options.Create(new PerformanceOptions()));

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(To, From));
        Assert.Equal(0, reader.Calls);
    }

    // Test of beide datums en de cancellation token goed worden doorgegeven aan de logreader.
    [Fact]
    public async Task GetAsync_PassesDatesAndCancellationTokenToReader()
    {
        var reader = new FakeReader(Entries(10));
        using var cancellation = new CancellationTokenSource();
        var service = new PerformanceMetricsService(reader, Options.Create(new PerformanceOptions()));

        await service.GetAsync(From, To, cancellation.Token);

        Assert.Equal(1, reader.Calls);
        Assert.Equal(From, reader.From);
        Assert.Equal(To, reader.To);
        Assert.Equal(cancellation.Token, reader.Token);
    }

    private static PerformanceMetricsService CreateService(PerformanceLogEntry[] entries, double threshold = 300)
        => new(new FakeReader(entries), Options.Create(new PerformanceOptions { ThresholdMs = threshold }));

    private static PerformanceLogEntry[] Entries(params double[] durations)
        => durations.Select((duration, index) => new PerformanceLogEntry
        {
            Endpoint = $"/api/v2/items/{index}",
            DurationMs = duration,
            Timestamp = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero).AddSeconds(index)
        }).ToArray();

    private sealed class FakeReader(PerformanceLogEntry[] entries) : IPerformanceLogReader
    {
        public int Calls { get; private set; }
        public DateOnly From { get; private set; }
        public DateOnly To { get; private set; }
        public CancellationToken Token { get; private set; }

        public Task<IReadOnlyList<PerformanceLogEntry>> ReadAsync(DateOnly from, DateOnly to,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            From = from;
            To = to;
            Token = cancellationToken;
            return Task.FromResult<IReadOnlyList<PerformanceLogEntry>>(entries);
        }
    }
}
