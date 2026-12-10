public sealed class RateLimitConfigurationConflictException : Exception
{
    public RateLimitConfigurationConflictException(Exception innerException)
        : base("A rate limit configuration already exists for this endpoint and API key scope.", innerException)
    {
    }
}
