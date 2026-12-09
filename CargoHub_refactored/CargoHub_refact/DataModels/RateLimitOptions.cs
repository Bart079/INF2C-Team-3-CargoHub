public sealed class RateLimitOptions
{
    public int PermitLimit { get; set; } = 60;
    public int WindowSeconds { get; set; } = 60;
    public int SegmentsPerWindow { get; set; } = 6;

    public bool IsValid()
    {
        return PermitLimit > 0 && WindowSeconds > 0 &&
            SegmentsPerWindow > 0 && SegmentsPerWindow <= WindowSeconds;
    }
}
