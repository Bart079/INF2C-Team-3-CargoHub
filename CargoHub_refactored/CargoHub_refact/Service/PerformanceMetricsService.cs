using Microsoft.Extensions.Options;

public class PerformanceMetricsService : IPerformanceMetricsService
{
    private readonly IPerformanceLogReader _reader;
    private readonly PerformanceOptions _options;

    public PerformanceMetricsService(
        IPerformanceLogReader reader,
        IOptions<PerformanceOptions> options)
    {
        _reader = reader;
        _options = options.Value;
    }

    public async Task<PerformanceMetricsResponse> GetAsync(
        DateOnly from, DateOnly to,
        CancellationToken cancellationToken = default)
    {
        if (from > to)
            throw new ArgumentException("From must be on or before to.");

        var entries = await _reader.ReadAsync(from, to, cancellationToken);

        // Dezelfde grenswaarde gebruiken als bij de notificaties.
        int within = entries.Count(entry =>
            !_options.IsThresholdExceeded(entry.DurationMs));

        return new PerformanceMetricsResponse
        {
            From = from,
            To = to,
            ThresholdMs = _options.ThresholdMs,
            TotalRequests = entries.Count,
            RequestsWithinThreshold = within,
            RequestsAboveThreshold = entries.Count - within,
            PercentageWithinThreshold = entries.Count == 0
                ? 0
                : Math.Round(100.0 * within / entries.Count, 2),
            Requests = entries
        };
    }
}
