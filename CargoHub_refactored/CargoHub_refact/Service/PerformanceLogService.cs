using System.Text.Json;
using System.Globalization;

public class PerformanceLogService : IPerformanceLogService, IPerformanceLogReader
{
    private readonly string _logDirectory;
    // Semaphore voorkomt dat meerdere threads tegelijk proberen te schrijven naar het logbestand, wat kan leiden tot corruptie
    private readonly SemaphoreSlim _lock = new(1, 1);

    public PerformanceLogService(string logDirectory)
    {
        _logDirectory = logDirectory;
    }

    public async Task LogAsync(PerformanceLogEntry entry)
    {
        string date = entry.Timestamp.UtcDateTime.ToString(
            "dd-MM-yyyy",
            CultureInfo.InvariantCulture);

        string fileName = $"perf-{date}.log";

        string filePath = Path.Combine(
            _logDirectory,
            fileName);

        // Serialiseer configureert de PerformanceLogEntry naar JSON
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

    public async Task<IReadOnlyList<PerformanceLogEntry>> ReadAsync(
        DateOnly from, DateOnly to,
        CancellationToken cancellationToken = default)
    {
        if (from > to)
            throw new ArgumentException("From must be on or before to.");

        var entries = new List<PerformanceLogEntry>();

        if (!Directory.Exists(_logDirectory))
            return entries;

        // Alleen dagelijkse logbestanden binnen het opgegeven bereik openen.
        foreach (string filePath in Directory.EnumerateFiles(_logDirectory, "perf-*.log"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string name = Path.GetFileNameWithoutExtension(filePath);

            if (!name.StartsWith("perf-", StringComparison.Ordinal) ||
                !DateOnly.TryParseExact(name[5..], "dd-MM-yyyy",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var fileDate) ||
                fileDate < from || fileDate > to)
                continue;

            // Dezelfde lock als bij het schrijven, zodat we geen halve JSON-regel lezen.
            await _lock.WaitAsync(cancellationToken);
            try
            {
                using var stream = new FileStream(filePath, FileMode.Open,
                    FileAccess.Read, FileShare.ReadWrite, 4096, useAsync: true);
                using var reader = new StreamReader(stream);

                while (await reader.ReadLineAsync(cancellationToken) is string line)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    var entry = JsonSerializer.Deserialize<PerformanceLogEntry>(line);
                    if (entry is null || string.IsNullOrWhiteSpace(entry.Endpoint) ||
                        entry.Timestamp == default || !double.IsFinite(entry.DurationMs) ||
                        entry.DurationMs < 0)
                        throw new InvalidDataException("Invalid performance log entry.");

                    var date = DateOnly.FromDateTime(entry.Timestamp.UtcDateTime);
                    if (date >= from && date <= to)
                        entries.Add(entry);
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        return entries.OrderBy(entry => entry.Timestamp).ToList();
    }
}