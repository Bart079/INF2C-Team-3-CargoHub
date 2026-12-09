using Microsoft.Extensions.Options;

public sealed class RateLimitConfigurationService : IRateLimitConfigurationService
{
    private readonly RateLimitOptions _options;

    public RateLimitConfigurationService(IOptions<RateLimitOptions> options)
    {
        _options = options.Value;
    }

    public RateLimitOptions GetOptions(string method, string route)
    {
        // FR-5 kan hier later specifieke configuraties per endpoint ophalen.
        return _options;
    }
}
