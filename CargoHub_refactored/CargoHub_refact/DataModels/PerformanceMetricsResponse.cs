using System.Text.Json.Serialization;

public class PerformanceMetricsResponse
{
    [JsonPropertyName("from")]
    public DateOnly From { get; set; }

    [JsonPropertyName("to")]
    public DateOnly To { get; set; }

    [JsonPropertyName("threshold_ms")]
    public double ThresholdMs { get; set; }

    [JsonPropertyName("total_requests")]
    public int TotalRequests { get; set; }

    [JsonPropertyName("requests_within_threshold")]
    public int RequestsWithinThreshold { get; set; }

    [JsonPropertyName("requests_above_threshold")]
    public int RequestsAboveThreshold { get; set; }

    [JsonPropertyName("percentage_within_threshold")]
    public double PercentageWithinThreshold { get; set; }

    [JsonPropertyName("requests")]
    public IReadOnlyList<PerformanceLogEntry> Requests { get; set; }
        = Array.Empty<PerformanceLogEntry>();
}
