
namespace Project.Logic.Configuration;

public class ResendOptions
{
    public bool Enable { get; set; } = false;
    public string ApiKey { get; set; } = string.Empty;
    public string FromEmail { get; set; } = "test@hoofr.dev";
}
