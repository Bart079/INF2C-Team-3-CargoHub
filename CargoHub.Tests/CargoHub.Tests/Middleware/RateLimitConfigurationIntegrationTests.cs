using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Project.Middleware;

public class RateLimitConfigurationIntegrationTests
{
    // Test of de configuratie uit ASP.NET Core bij de configuratieservice terechtkomt.
    [Fact]
    public void RegisteredService_UsesApplicationConfiguration()
    {
        using var provider = CreateProvider(8, 24, 4);
        provider.GetRequiredService<IStartupValidator>().Validate();

        var service = provider.GetRequiredService<IRateLimitConfigurationService>();
        var options = service.GetOptions("GET", "/api/v2/clients");

        Assert.Equal(8, options.PermitLimit);
        Assert.Equal(24, options.WindowSeconds);
        Assert.Equal(4, options.SegmentsPerWindow);
        Assert.Same(service, provider.GetRequiredService<IRateLimitConfigurationService>());
    }

    // Test of ongeldige instellingen bij de opstartvalidatie worden afgewezen.
    [Theory]
    [InlineData(0, 60, 6)]
    [InlineData(60, 0, 6)]
    [InlineData(60, 60, 0)]
    [InlineData(60, 5, 6)]
    public void StartupValidation_InvalidConfiguration_Throws(int permits, int window, int segments)
    {
        using var provider = CreateProvider(permits, window, segments);
        var validator = provider.GetRequiredService<IStartupValidator>();

        var exception = Assert.Throws<OptionsValidationException>(() => validator.Validate());

        Assert.Contains("Invalid rate limiting configuration.", exception.Failures);
    }

    private static ServiceProvider CreateProvider(int permits, int window, int segments)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:PermitLimit"] = permits.ToString(),
                ["RateLimiting:WindowSeconds"] = window.ToString(),
                ["RateLimiting:SegmentsPerWindow"] = segments.ToString()
            }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCargoHubRateLimiting(configuration);
        return services.BuildServiceProvider();
    }
}
