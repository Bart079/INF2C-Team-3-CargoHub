public interface IPerformanceMetricsService
{
    Task<PerformanceMetricsResponse> GetAsync(
        DateOnly from, DateOnly to,
        CancellationToken cancellationToken = default);
}
