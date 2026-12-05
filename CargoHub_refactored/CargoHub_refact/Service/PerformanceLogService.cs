using System.Text.Json;
using System.Globalization;

public class PerformanceLogService :
    IPerformanceLogService, IDisposable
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

    public void Dispose()
    {
        _lock.Dispose();
    }
}