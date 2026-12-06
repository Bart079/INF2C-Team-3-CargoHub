using System.Text.Json.Serialization;

public sealed class AccessLogEntry
{
    [JsonPropertyName("endpoint")]
    public string Endpoint { get; set; } = string.Empty;

    [JsonPropertyName("account")]
    public int Account { get; set; } = -1;

    [JsonPropertyName("role")]
    public string Role { get; set; } = "unauthorized";

    [JsonPropertyName("timestamp")]
    public DateTimeOffset Timestamp { get; set; }
}
