public interface IRateLimitConfigurationService
{
    RateLimitOptions GetOptions(string method, string route);
}
