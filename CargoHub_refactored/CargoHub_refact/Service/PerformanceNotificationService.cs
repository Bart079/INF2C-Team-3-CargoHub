using System.Threading.Channels;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

public class PerformanceNotificationService
    : BackgroundService, IPerformanceNotificationService
{
    private readonly Channel<PerformanceLogEntry> _queue;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PerformanceOptions _options;
    private readonly ILogger<PerformanceNotificationService> _logger;

    public PerformanceNotificationService(
        IHttpClientFactory httpClientFactory,
        IOptions<PerformanceOptions> options,
        ILogger<PerformanceNotificationService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
        _queue = Channel.CreateBounded<PerformanceLogEntry>(
            new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });
    }

    public void Enqueue(PerformanceLogEntry entry)
    {
        if (string.IsNullOrWhiteSpace(_options.DiscordWebhookUrl))
            return;

        if (!_queue.Writer.TryWrite(entry))
        {
            _logger.LogWarning("Performance notification queue is full.");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var entry in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            await SendNotificationAsync(entry, stoppingToken);
        }
    }

    private async Task SendNotificationAsync(
        PerformanceLogEntry entry, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.DiscordWebhookUrl))
            return;

        try
        {
            using var client = _httpClientFactory.CreateClient("PerformanceNotifications");
            var payload = new
            {
                content =
                    $"**CargoHub Performance Warning**\n" +
                    $"Endpoint: `{entry.Endpoint}`\n" +
                    $"Duration: {entry.DurationMs:F2} ms\n" +
                    $"Threshold: {_options.ThresholdMs} ms\n" +
                    $"Timestamp: {entry.Timestamp:O}",
                allowed_mentions = new { parse = Array.Empty<string>() }
            };

            using var response = await client.PostAsJsonAsync(
                _options.DiscordWebhookUrl, payload, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Performance notification failed. Status: {StatusCode}",
                    response.StatusCode);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            _logger.LogError("Failed to send performance notification.");
        }
    }
}
