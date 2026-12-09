using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Project.DataAccess;

public sealed class RateLimitConfigurationManagementService : IRateLimitConfigurationManagementService
{
    // Voorlopige bovengrenzen om te grote timers en segmentarrays te voorkomen.
    private const int MaxWindowSeconds = 86400;
    private const int MaxSegmentsPerWindow = 3600;

    private static readonly HashSet<string> AllowedMethods = new(StringComparer.Ordinal)
    {
        "GET", "HEAD", "POST", "PUT", "DELETE", "PATCH"
    };

    private readonly EndpointDataSource _endpoints;
    private readonly RateLimitOptions _defaults;
    private readonly RateLimitConfigurationService _active;

    public RateLimitConfigurationManagementService(
        EndpointDataSource endpoints, IOptions<RateLimitOptions> options,
        RateLimitConfigurationService active)
    {
        _endpoints = endpoints;
        _defaults = options.Value;
        _active = active;
    }

    public Task<IEnumerable<RateLimitConfigurationModel>> GetAllAsync()
        => RateLimitConfigurationAcces.GetAll();

    public Task<RateLimitConfigurationModel?> GetByIdAsync(int id)
        => id <= 0 ? Task.FromResult<RateLimitConfigurationModel?>(null)
            : RateLimitConfigurationAcces.GetById(id);

    public async Task<RateLimitConfigurationModel> CreateAsync(RateLimitConfigurationModel model)
    {
        var configuration = await ValidateAsync(model);
        try
        {
            return await _active.ChangeAsync(() => RateLimitConfigurationAcces.Create(configuration));
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067)
        {
            // De unieke index voorkomt ook dubbele configuraties bij gelijktijdige requests.
            throw new RateLimitConfigurationConflictException(ex);
        }
    }

    public async Task<bool> UpdateAsync(int id, RateLimitConfigurationModel model)
    {
        if (id <= 0 || await RateLimitConfigurationAcces.GetById(id) is null)
            return false;

        var configuration = await ValidateAsync(model);
        try
        {
            return await _active.ChangeAsync(() => RateLimitConfigurationAcces.Update(id, configuration));
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new RateLimitConfigurationConflictException(ex);
        }
    }

    public Task<bool> DeleteAsync(int id)
        => id <= 0 ? Task.FromResult(false) : _active.ChangeAsync(() => RateLimitConfigurationAcces.Delete(id));

    // Lees de effectieve databaseconfiguratie voor beheer en verificatie.
    public async Task<RateLimitOptions> GetEffectiveOptionsAsync(int userId, string method, string route)
    {
        if (userId <= 0)
            throw new ArgumentException("API key ID must be positive.", nameof(userId));

        var (normalizedMethod, normalizedRoute) = NormalizeEndpoint(method, route);
        var configuration = await RateLimitConfigurationAcces.GetApplicable(
            userId, normalizedMethod, normalizedRoute);

        return new RateLimitOptions
        {
            PermitLimit = configuration?.PermitLimit ?? _defaults.PermitLimit,
            WindowSeconds = configuration?.WindowSeconds ?? _defaults.WindowSeconds,
            SegmentsPerWindow = configuration?.SegmentsPerWindow ?? _defaults.SegmentsPerWindow
        };
    }

    private async Task<RateLimitConfigurationModel> ValidateAsync(RateLimitConfigurationModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var (method, route) = NormalizeEndpoint(model.Method, model.Route);

        // Alleen echte controller-endpoints met de juiste HTTP-methode zijn configureerbaar.
        var endpointExists = _endpoints.Endpoints.OfType<RouteEndpoint>().Any(endpoint =>
            endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is not null &&
            endpoint.RoutePattern.RawText is string pattern &&
            NormalizeRoute(pattern) == route &&
            endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods
                .Contains(method, StringComparer.OrdinalIgnoreCase) == true);

        if (!endpointExists)
            throw new ArgumentException("The endpoint and HTTP method do not exist.");

        var options = new RateLimitOptions
        {
            PermitLimit = model.PermitLimit,
            WindowSeconds = model.WindowSeconds,
            SegmentsPerWindow = model.SegmentsPerWindow
        };
        if (!options.IsValid())
            throw new ArgumentException("Rate limits, window and segments must be positive, and segments cannot exceed the window.");
        if (options.WindowSeconds > MaxWindowSeconds || options.SegmentsPerWindow > MaxSegmentsPerWindow)
            throw new ArgumentException($"Window cannot exceed {MaxWindowSeconds} seconds and segments cannot exceed {MaxSegmentsPerWindow}.");

        if (model.UserId is int userId &&
            (userId <= 0 || !await RateLimitConfigurationAcces.ApiKeyExists(userId)))
            throw new ArgumentException("The API key ID does not exist.", nameof(model.UserId));

        // Neem geen ID uit de requestbody over; de database of URL bepaalt het ID.
        return new RateLimitConfigurationModel
        {
            Method = method,
            Route = route,
            UserId = model.UserId,
            PermitLimit = options.PermitLimit,
            WindowSeconds = options.WindowSeconds,
            SegmentsPerWindow = options.SegmentsPerWindow
        };
    }

    private static (string Method, string Route) NormalizeEndpoint(string method, string route)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentException.ThrowIfNullOrWhiteSpace(route);
        method = method.Trim().ToUpperInvariant();
        if (!AllowedMethods.Contains(method))
            throw new ArgumentException("Unsupported HTTP method.", nameof(method));
        return (method, NormalizeRoute(route.Trim()));
    }

    private static string NormalizeRoute(string route)
        => "/" + route.TrimStart('/').ToLowerInvariant();
}
