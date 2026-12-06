using System.Diagnostics;

namespace Project.Middleware;

public class PerformanceMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IPerformanceLogService _performanceLogService;
    private readonly IAccessLogService _accessLogService;
    private readonly ILogger<PerformanceMiddleware> _logger;

    public PerformanceMiddleware(
        RequestDelegate next,
        IPerformanceLogService performanceLogService,
        IAccessLogService accessLogService,
        ILogger<PerformanceMiddleware> logger)
    {
        _next = next;
        _performanceLogService = performanceLogService;
        _accessLogService = accessLogService;
        _logger = logger;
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

            var accessEntry = new AccessLogEntry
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
        });

        await _next(context);
    }
}