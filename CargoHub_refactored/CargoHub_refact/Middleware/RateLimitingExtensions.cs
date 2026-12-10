using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;

namespace Project.Middleware;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddCargoHubRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<RateLimitOptions>()
            .Bind(configuration.GetSection("RateLimiting"))
            .Validate(options => options.IsValid(),
                "Invalid rate limiting configuration.")
            .ValidateOnStart();

        services.AddSingleton<RateLimitConfigurationService>();
        services.AddSingleton<IRateLimitConfigurationService>(provider =>
            provider.GetRequiredService<RateLimitConfigurationService>());

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<
                HttpContext, (int UserId, string Method, string Route, long Revision)>(CreatePartition);

            options.OnRejected = async (rejection, cancellationToken) =>
            {
                var context = rejection.HttpContext;

                // Geef indien beschikbaar aan wanneer een client opnieuw kan proberen.
                if (rejection.Lease.TryGetMetadata(MetadataName.RetryAfter,
                    out var retryAfter))
                {
                    context.Response.Headers["Retry-After"] =
                        Math.Ceiling(retryAfter.TotalSeconds)
                            .ToString(CultureInfo.InvariantCulture);
                }

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = "The request was rejected due to rate limiting. Please try again later.",
                    Instance = context.Request.Path
                };

                await context.Response.WriteAsJsonAsync(problem,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };
        });

        return services;
    }

    private static RateLimitPartition<(int UserId, string Method, string Route, long Revision)>
        CreatePartition(HttpContext context)
    {
        var userId = ApiRequestIdentity.GetUserId(context);
        var endpoint = context.GetEndpoint() as RouteEndpoint;

        // Alleen gevalideerde API-keys op bestaande controller-endpoints limiteren.
        // Het openbare health-endpoint blijft hierdoor beschikbaar.
        if (userId is null || endpoint is null ||
            endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is null ||
            endpoint.RoutePattern.RawText is not string route)
        {
            return RateLimitPartition.GetNoLimiter((0, string.Empty, string.Empty, 0L));
        }

        string method = context.Request.Method.ToUpperInvariant();
        // Gebruik het routepatroon in plaats van een URL met een resource-ID.
        route = "/" + route.TrimStart('/').ToLowerInvariant();

        var configuration = context.RequestServices
            .GetRequiredService<IRateLimitConfigurationService>();
        var (settings, revision) = configuration.GetActiveOptions(userId.Value, method, route);

        // Iedere API-key en endpointcombinatie krijgt een eigen teller.
        return RateLimitPartition.GetSlidingWindowLimiter(
            (userId.Value, method, route, revision),
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = settings.PermitLimit,
                Window = TimeSpan.FromSeconds(settings.WindowSeconds),
                SegmentsPerWindow = settings.SegmentsPerWindow,
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true
            });
    }
}
