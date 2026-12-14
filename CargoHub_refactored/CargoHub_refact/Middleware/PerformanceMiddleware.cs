using System.Diagnostics;
using Microsoft.Extensions.Options;

namespace Project.Middleware;

public class PerformanceMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IPerformanceLogService _performanceLogService;
    private readonly IAccessLogService _accessLogService;
    private readonly ILogger<PerformanceMiddleware> _logger;
    private readonly IPerformanceNotificationService _notificationService;
    private readonly PerformanceOptions _options;

    public PerformanceMiddleware(
        RequestDelegate next,
        IPerformanceLogService performanceLogService,
        IAccessLogService accessLogService,
        ILogger<PerformanceMiddleware> logger,
        IPerformanceNotificationService notificationService,
        IOptions<PerformanceOptions> options)
    {
        _next = next;
        _performanceLogService = performanceLogService;
        _accessLogService = accessLogService;
        _logger = logger;
        _notificationService = notificationService;
        _options = options.Value;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();

        string endpoint = context.Request.Path.ToString();

        context.Response.OnCompleted(async () =>
        {
            stopwatch.Stop();

            var entry = new PerformanceLogEntry
            {
                Endpoint = endpoint,
                DurationMs = stopwatch.Elapsed.TotalMilliseconds,
                Timestamp = DateTimeOffset.UtcNow
            };

            try
            {
                await _performanceLogService.LogAsync(entry);
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to write performance log");
            }

            var accessEntry = new AccessLogEntryModel
            {
                Endpoint = endpoint,
                Account = ApiRequestIdentity.GetAccountId(context) ?? -1,
                Role = ApiRequestIdentity.GetRole(context) ?? "unauthorized",
                Timestamp = DateTimeOffset.UtcNow
            };

            try
            {
                await _accessLogService.LogAsync(accessEntry);
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to write access log");
            }

            if (_options.IsThresholdExceeded(entry.DurationMs))
            {
                _logger.LogWarning(
                    "Performance threshold exceeded. Endpoint: {Endpoint}, " +
                    "Duration: {DurationMs} ms, Threshold: {ThresholdMs} ms",
                    entry.Endpoint, entry.DurationMs, _options.ThresholdMs);

                _notificationService.Enqueue(entry);
            }
        });

        await _next(context);
    }
}