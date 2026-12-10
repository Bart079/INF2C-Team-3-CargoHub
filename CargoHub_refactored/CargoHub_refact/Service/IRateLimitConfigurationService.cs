public interface IRateLimitConfigurationService
{
    RateLimitOptions GetOptions(string method, string route);
    (RateLimitOptions Options, long Revision) GetActiveOptions(int userId, string method, string route);
}
