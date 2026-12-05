public interface IPerformanceLogService
{
    Task LogAsync(PerformanceLogEntry entry);
}