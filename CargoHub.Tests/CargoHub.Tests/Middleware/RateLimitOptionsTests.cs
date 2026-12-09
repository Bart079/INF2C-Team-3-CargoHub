using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Project.Middleware;

public class RateLimitOptionsTests
{
    // Test of de standaardconfiguratie overeenkomt met de gekozen Sliding Window instellingen.
    [Fact]
    public void DefaultOptions_AreValid()
    {
        var options = new RateLimitOptions();

        Assert.Equal(60, options.PermitLimit);
        Assert.Equal(60, options.WindowSeconds);
        Assert.Equal(6, options.SegmentsPerWindow);
        Assert.True(options.IsValid());
    }

    // Test of alleen geldige limieten, tijdvensters en aantallen segmenten worden toegestaan.
    [Theory]
    [InlineData(1, 1, 1, true)]
    [InlineData(100, 120, 12, true)]
    [InlineData(3, 10, 10, true)]
    [InlineData(0, 60, 6, false)]
    [InlineData(-1, 60, 6, false)]
    [InlineData(60, 0, 6, false)]
    [InlineData(60, -1, 6, false)]
    [InlineData(60, 60, 0, false)]
    [InlineData(60, 60, -1, false)]
    [InlineData(60, 5, 6, false)]
    public void IsValid_ValidatesConfiguration(int permits, int window, int segments, bool expected)
    {
        var options = new RateLimitOptions
        {
            PermitLimit = permits,
            WindowSeconds = window,
            SegmentsPerWindow = segments
        };

        Assert.Equal(expected, options.IsValid());
    }

    // Test of de configuratieservice dezelfde standaardlimiet gebruikt voor verschillende endpoints.
    [Theory]
    [InlineData("GET", "/api/v2/clients")]
    [InlineData("POST", "/api/v2/items")]
    public void ConfigurationService_ReturnsConfiguredDefaults(string method, string route)
    {
        var service = new RateLimitConfigurationService(Options.Create(new RateLimitOptions
        {
            PermitLimit = 12,
            WindowSeconds = 30,
            SegmentsPerWindow = 3
        }));

        var options = service.GetOptions(method, route);

        Assert.Equal(12, options.PermitLimit);
        Assert.Equal(30, options.WindowSeconds);
        Assert.Equal(3, options.SegmentsPerWindow);
    }

    // Test of het API-key-ID uit de requestcontext wordt opgehaald.
    [Fact]
    public void GetUserId_WithIdentity_ReturnsUserId()
    {
        var context = new DefaultHttpContext();
        context.Items[ApiRequestIdentity.UserIdKey] = 12;
        context.Items[ApiRequestIdentity.AccountIdKey] = 34;

        Assert.Equal(12, ApiRequestIdentity.GetUserId(context));
    }

    // Test of een ontbrekend API-key-ID niet als een geldige identiteit wordt gezien.
    [Fact]
    public void GetUserId_WithoutIdentity_ReturnsNull()
    {
        var context = new DefaultHttpContext();
        context.Items[ApiRequestIdentity.AccountIdKey] = 34;

        Assert.Null(ApiRequestIdentity.GetUserId(context));
    }

    // Test of ongeldige waarden niet als een API-key-ID worden gebruikt.
    [Theory]
    [InlineData("12")]
    [InlineData(null)]
    public void GetUserId_WithInvalidValue_ReturnsNull(string? value)
    {
        var context = new DefaultHttpContext();
        context.Items[ApiRequestIdentity.UserIdKey] = value;

        Assert.Null(ApiRequestIdentity.GetUserId(context));
    }
}
