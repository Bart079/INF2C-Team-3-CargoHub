public class PerformanceOptions
{
    public string LogDirectory { get; set; }
        = "Logs/Performance";

    public double ThresholdMs { get; set; } = 300;

    public string? DiscordWebhookUrl { get; set; }

    public bool IsThresholdExceeded(double durationMs)
    {
        return durationMs > ThresholdMs;
    }
}