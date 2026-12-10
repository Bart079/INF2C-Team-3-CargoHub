public sealed class RateLimitConfigurationModel
{
    public int Id { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Route { get; set; } = string.Empty;
    public int? UserId { get; set; }
    public int PermitLimit { get; set; }
    public int WindowSeconds { get; set; }
    public int SegmentsPerWindow { get; set; }
}
