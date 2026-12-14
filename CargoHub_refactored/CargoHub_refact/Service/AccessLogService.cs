using System.Globalization;
using System.Text.Json;

public sealed class AccessLogService : IAccessLogService
{
    private readonly string _logDirectory;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public AccessLogService(string logDirectory)
    {
        _logDirectory = logDirectory;
    }

    public async Task LogAsync(AccessLogEntryModel entry)
    {
        string date = entry.Timestamp.UtcDateTime.ToString(
            "dd-MM-yyyy",
            CultureInfo.InvariantCulture);

        string filePath = Path.Combine(
            _logDirectory,
            $"access-{date}.log");

        string json = JsonSerializer.Serialize(entry);

        await _lock.WaitAsync();

        try
        {
            Directory.CreateDirectory(_logDirectory);
            await File.AppendAllTextAsync(
                filePath,
                json + Environment.NewLine);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<IReadOnlyList<AccessLogEntryModel>> GetAuditEntriesAsync(
        DateTimeOffset from,
        DateTimeOffset to)
    {
        await _lock.WaitAsync();

        try
        {
            var entries = new List<AccessLogEntryModel>();

            if (Directory.Exists(_logDirectory))
            {
                foreach (string filePath in Directory.GetFiles(
                    _logDirectory,
                    "access-*.log"))
                {
                    string[] lines = await File.ReadAllLinesAsync(filePath);

                    foreach (string line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line))
                        {
                            continue;
                        }

                        var entry = JsonSerializer.Deserialize<AccessLogEntryModel>(
                            line)
                            ?? throw new JsonException(
                                $"Could not deserialize access log entry in '{filePath}'.");

                        if (entry.Timestamp >= from && entry.Timestamp <= to)
                        {
                            entries.Add(entry);
                        }
                    }
                }
            }

            return entries
                .OrderBy(entry => entry.Timestamp)
                .ToArray();
        }
        finally
        {
            _lock.Release();
        }
    }
}
