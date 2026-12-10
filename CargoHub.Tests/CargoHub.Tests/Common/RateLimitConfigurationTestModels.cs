using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Options;

internal static class RateLimitConfigurationTestModels
{
    public const string Clients = "/api/v2/clients";
    public const string ClientTest = "/api/v2/clients/test";

    public static RateLimitConfigurationModel Configuration(int permits = 3, int? userId = null,
        string method = "GET", string route = Clients, int window = 3600, int segments = 1) => new()
    {
        Method = method, Route = route, UserId = userId, PermitLimit = permits,
        WindowSeconds = window, SegmentsPerWindow = segments
    };

    public static IOptions<RateLimitOptions> Defaults() => Options.Create(new RateLimitOptions
    {
        PermitLimit = 8, WindowSeconds = 3600, SegmentsPerWindow = 1
    });

    // Echte route-metadata zonder dat voor servicevalidatie een webserver gestart hoeft te worden.
    public static EndpointDataSource Endpoints() => new DefaultEndpointDataSource(
        Endpoint("api/v2/clients", "GET", "POST"),
        Endpoint("api/v2/clients/{id:int}", "GET"),
        Endpoint("api/v2/clients/test", "GET"),
        Endpoint("api/v2/health", false, "GET"));

    private static RouteEndpoint Endpoint(string route, params string[] methods)
        => Endpoint(route, true, methods);

    private static RouteEndpoint Endpoint(string route, bool controller, params string[] methods)
    {
        var builder = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse(route), 0);
        if (controller)
            builder.Metadata.Add(new ControllerActionDescriptor());
        builder.Metadata.Add(new HttpMethodMetadata(methods));
        return (RouteEndpoint)builder.Build();
    }
}
