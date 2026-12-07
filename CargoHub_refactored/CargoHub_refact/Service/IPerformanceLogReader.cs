public interface IPerformanceLogReader
{
    Task<IReadOnlyList<PerformanceLogEntry>> ReadAsync(
        DateOnly from, DateOnly to,
        CancellationToken cancellationToken = default);
}
