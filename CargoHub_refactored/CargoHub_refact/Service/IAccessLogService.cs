public interface IAccessLogService
{
    Task LogAsync(AccessLogEntry entry);

    Task<IReadOnlyList<AccessLogEntry>> GetAuditEntriesAsync(
        DateTimeOffset from,
        DateTimeOffset to);
}
