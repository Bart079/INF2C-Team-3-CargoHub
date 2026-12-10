public interface IAccessLogService
{
    Task LogAsync(AccessLogEntryModel entry);

    Task<IReadOnlyList<AccessLogEntryModel>> GetAuditEntriesAsync(
        DateTimeOffset from,
        DateTimeOffset to);
}
