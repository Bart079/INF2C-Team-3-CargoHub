using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

public class HealthEndpointTests
    : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public HealthEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
            builder.UseEnvironment("Testing"));
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Health_WithoutApiKey_Returns200OK()
    {
        // Act
        var response = await _client.GetAsync("/api/v2/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Health_ReturnsHealthyResponse()
    {
        // Act
        var response = await _client.GetAsync("/api/v2/health");
        var content = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", content);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}