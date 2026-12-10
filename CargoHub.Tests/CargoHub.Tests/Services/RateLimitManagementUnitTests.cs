using static RateLimitConfigurationTestModels;

public class RateLimitManagementUnitTests
{
    private static RateLimitConfigurationManagementService CreateService()
        => new(Endpoints(), Defaults(), new RateLimitConfigurationService(Defaults()));

    // Test de invoercontrole zonder database of webserver te starten.
    [Theory]
    [InlineData("", "/api/v2/clients", 3, 60, 6, null)]
    [InlineData("BREW", "/api/v2/clients", 3, 60, 6, null)]
    [InlineData("GET", " ", 3, 60, 6, null)]
    [InlineData("GET", "/api/v2/missing", 3, 60, 6, null)]
    [InlineData("DELETE", "/api/v2/clients", 3, 60, 6, null)]
    [InlineData("GET", "/api/v2/clients/1", 3, 60, 6, null)]
    [InlineData("GET", "/api/v2/health", 3, 60, 6, null)]
    [InlineData("GET", "/api/v2/clients", 0, 60, 6, null)]
    [InlineData("GET", "/api/v2/clients", -1, 60, 6, null)]
    [InlineData("GET", "/api/v2/clients", 3, 0, 1, null)]
    [InlineData("GET", "/api/v2/clients", 3, 60, 0, null)]
    [InlineData("GET", "/api/v2/clients", 3, 5, 6, null)]
    [InlineData("GET", "/api/v2/clients", 3, 86401, 1, null)]
    [InlineData("GET", "/api/v2/clients", 3, 4000, 3601, null)]
    [InlineData("GET", "/api/v2/clients", 3, 60, 6, 0)]
    public async Task Create_InvalidInput_ThrowsArgumentException(string method, string route,
        int permits, int window, int segments, int? userId)
    {
        var model = Configuration(permits, userId, method, route, window, segments);
        await Assert.ThrowsAnyAsync<ArgumentException>(() => CreateService().CreateAsync(model));
    }

    // Test of een leeg model wordt geweigerd voordat databasewerk wordt uitgevoerd.
    [Fact]
    public async Task Create_NullModel_Throws()
        => await Assert.ThrowsAsync<ArgumentNullException>(() => CreateService().CreateAsync(null!));

    // Test of ongeldige IDs worden afgehandeld zonder databasequery.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task InvalidId_ReturnsNotFound(int id)
    {
        var service = CreateService();
        Assert.Null(await service.GetByIdAsync(id));
        Assert.False(await service.UpdateAsync(id, Configuration()));
        Assert.False(await service.DeleteAsync(id));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetEffectiveOptionsAsync(id, "GET", Clients));
    }

    // Test of een teruggegeven configuratie de interne standaardwaarden niet kan wijzigen.
    [Fact]
    public void ActiveOptions_ReturnsIndependentCopy()
    {
        var service = new RateLimitConfigurationService(Defaults());
        var first = service.GetActiveOptions(1, "GET", Clients);
        first.Options.PermitLimit = 999;
        var second = service.GetActiveOptions(1, "GET", Clients);
        Assert.Equal(8, second.Options.PermitLimit);
        Assert.Equal(first.Revision, second.Revision);
    }
}
