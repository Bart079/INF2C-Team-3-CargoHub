using Dapper;
using Microsoft.Data.Sqlite;
using Project.DataAccess;
using Project.Migrations;
using static RateLimitConfigurationTestModels;

public class RateLimitManagementIntegrationTests : IDisposable
{
    private readonly RateLimitConfigurationTestDatabase _database = new();

    private static RateLimitConfigurationManagementService Management(RateLimitConfigurationService active)
        => new(Endpoints(), Defaults(), active);

    // Test of de echte migratie herhaalbaar is en bestaande configuraties behoudt.
    [Fact]
    public async Task Migration_IsIdempotentAndPreservesData()
    {
        var row = await RateLimitConfigurationAcces.Create(Configuration(), _database.Path);
        RateLimitConfigurationMigration.Run(_database.Path);
        using var connection = DatabaseConnection.CreateConnection(_database.Path);
        await connection.OpenAsync();
        Assert.Equal(1L, await connection.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM SchemaMigrations WHERE migration_id = '2026-12-08-rate-limit-configuration-v1'"));
        Assert.Equal(row.Id, Assert.Single(await RateLimitConfigurationAcces.GetAll(_database.Path)).Id);
        Assert.Equal("ok", await connection.ExecuteScalarAsync<string>("PRAGMA integrity_check"));
    }

    // Test CRUD via de service en controleer normalisatie, gegenereerde IDs en ontbrekende records.
    [Fact]
    public async Task Crud_NormalizesAndPersistsConfiguration()
    {
        var service = Management(new RateLimitConfigurationService(Defaults()));
        var input = Configuration(method: " get ", route: " API/V2/CLIENTS ");
        input.Id = 999;
        var created = await service.CreateAsync(input);
        Assert.NotEqual(999, created.Id);
        Assert.True(created.Id > 0);
        Assert.Equal("GET", created.Method);
        Assert.Equal(Clients, created.Route);
        Assert.Equal(created.Id, Assert.Single(await service.GetAllAsync()).Id);
        Assert.True(await service.UpdateAsync(created.Id, Configuration(5)));
        Assert.Equal(5, (await service.GetByIdAsync(created.Id))!.PermitLimit);
        Assert.True(await service.DeleteAsync(created.Id));
        Assert.Null(await service.GetByIdAsync(created.Id));
        Assert.False(await service.UpdateAsync(created.Id, Configuration()));
        Assert.False(await service.DeleteAsync(created.Id));
        Assert.Empty(await service.GetAllAsync());
    }

    // Test databasevoorrang en de actieve cache voor algemene, specifieke en standaardlimieten.
    [Fact]
    public async Task Selection_UsesSpecificThenGeneralThenDefault()
    {
        var (_, first) = await _database.CreateKeyAsync();
        var (_, second) = await _database.CreateKeyAsync();
        var active = new RateLimitConfigurationService(Defaults());
        var service = Management(active);
        var general = await service.CreateAsync(Configuration(5));
        var specific = await service.CreateAsync(Configuration(2, first));
        Assert.Equal(2, (await service.GetEffectiveOptionsAsync(first, "get", "API/V2/CLIENTS")).PermitLimit);
        Assert.Equal(5, (await service.GetEffectiveOptionsAsync(second, "GET", Clients)).PermitLimit);
        Assert.Equal(8, (await service.GetEffectiveOptionsAsync(first, "POST", Clients)).PermitLimit);
        Assert.Equal(2, active.GetActiveOptions(first, "GET", Clients).Options.PermitLimit);
        Assert.Equal(5, active.GetActiveOptions(second, "GET", Clients).Options.PermitLimit);
        Assert.True(await service.DeleteAsync(specific.Id));
        Assert.Equal(5, active.GetActiveOptions(first, "GET", Clients).Options.PermitLimit);
        Assert.True(await service.DeleteAsync(general.Id));
        Assert.Equal(8, active.GetActiveOptions(first, "GET", Clients).Options.PermitLimit);
        Assert.Equal(8, (await service.GetEffectiveOptionsAsync(first, "GET", Clients)).PermitLimit);
    }

    // Test of alleen een gewijzigde effectieve configuratie een nieuwe revisie krijgt.
    [Fact]
    public async Task Cache_ChangesRevisionOnlyForAffectedScopes()
    {
        var (_, first) = await _database.CreateKeyAsync();
        var (_, second) = await _database.CreateKeyAsync();
        var active = new RateLimitConfigurationService(Defaults());
        var service = Management(active);
        var general = await service.CreateAsync(Configuration(5));
        await service.CreateAsync(Configuration(2, first));
        var specific = active.GetActiveOptions(first, "GET", Clients).Revision;
        var before = active.GetActiveOptions(second, "GET", Clients).Revision;
        var other = active.GetActiveOptions(second, "GET", ClientTest).Revision;
        Assert.True(await service.UpdateAsync(general.Id, Configuration(4)));
        var changed = active.GetActiveOptions(second, "GET", Clients).Revision;
        Assert.NotEqual(before, changed);
        Assert.Equal(specific, active.GetActiveOptions(first, "GET", Clients).Revision);
        Assert.Equal(other, active.GetActiveOptions(second, "GET", ClientTest).Revision);
        Assert.True(await service.UpdateAsync(general.Id, Configuration(4)));
        Assert.Equal(changed, active.GetActiveOptions(second, "GET", Clients).Revision);
    }

    // Test of wijzigingen bij verplaatsen naar een ander endpoint beide scopes bijwerken.
    [Fact]
    public async Task Update_MovingScopeRefreshesOldAndNewRoute()
    {
        var active = new RateLimitConfigurationService(Defaults());
        var service = Management(active);
        var row = await service.CreateAsync(Configuration(2));
        var before = active.GetActiveOptions(1, "GET", Clients).Revision;
        Assert.True(await service.UpdateAsync(row.Id, Configuration(4, route: ClientTest)));
        Assert.Equal(8, active.GetActiveOptions(1, "GET", Clients).Options.PermitLimit);
        Assert.NotEqual(before, active.GetActiveOptions(1, "GET", Clients).Revision);
        Assert.Equal(4, active.GetActiveOptions(1, "GET", ClientTest).Options.PermitLimit);
    }

    // Test unieke database-indexen via de service, ook bij het wijzigen naar een bestaande scope.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DuplicateCreateAndUpdate_ThrowConflictWithoutChangingCache(bool specific)
    {
        var (_, userId) = await _database.CreateKeyAsync();
        int? scope = specific ? userId : null;
        var active = new RateLimitConfigurationService(Defaults());
        var service = Management(active);
        var original = await service.CreateAsync(Configuration(3, scope));
        var other = await service.CreateAsync(Configuration(4, scope, route: ClientTest));
        var revision = active.GetActiveOptions(userId, "GET", Clients).Revision;
        await Assert.ThrowsAsync<RateLimitConfigurationConflictException>(() => service.CreateAsync(Configuration(7, scope)));
        await Assert.ThrowsAsync<RateLimitConfigurationConflictException>(() => service.UpdateAsync(other.Id, Configuration(7, scope)));
        Assert.Equal(2, (await service.GetAllAsync()).Count());
        Assert.Equal(3, (await service.GetByIdAsync(original.Id))!.PermitLimit);
        Assert.Equal(ClientTest, (await service.GetByIdAsync(other.Id))!.Route);
        Assert.Equal(revision, active.GetActiveOptions(userId, "GET", Clients).Revision);
    }

    // Test of een niet-bestaande API-key ook bij directe databaseopslag wordt geweigerd.
    [Fact]
    public async Task MissingApiKey_IsRejectedByServiceAndForeignKey()
    {
        var model = Configuration(userId: 99999);
        var service = Management(new RateLimitConfigurationService(Defaults()));
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(model));
        var exception = await Assert.ThrowsAsync<SqliteException>(() => RateLimitConfigurationAcces.Create(model, _database.Path));
        Assert.Equal(787, exception.SqliteExtendedErrorCode);
        Assert.Empty(await service.GetAllAsync());
    }

    // Test of de database ook bij directe SQL-opslag ongeldige limieten weigert.
    [Fact]
    public async Task InvalidLimits_AreRejectedByDatabase()
    {
        var exception = await Assert.ThrowsAsync<SqliteException>(() => RateLimitConfigurationAcces.Create(Configuration(0), _database.Path));
        Assert.Equal(19, exception.SqliteErrorCode);
    }

    // Test of configuraties uit een bestaande database bij een nieuwe cache worden geladen.
    [Fact]
    public async Task Initialize_LoadsPersistedConfiguration()
    {
        await RateLimitConfigurationAcces.Create(Configuration(4), _database.Path);
        var active = new RateLimitConfigurationService(Defaults());
        Assert.Equal(8, active.GetActiveOptions(1, "GET", Clients).Options.PermitLimit);
        await active.InitializeAsync();
        Assert.Equal(4, active.GetActiveOptions(1, "GET", Clients).Options.PermitLimit);
    }

    // Test dat twee beheerwijzigingen geen configuratie uit de actieve cache laten verdwijnen.
    [Fact]
    public async Task ConcurrentChanges_BothConfigurationsRemainActive()
    {
        var active = new RateLimitConfigurationService(Defaults());
        var service = Management(active);
        await Task.WhenAll(
            Task.Run(() => service.CreateAsync(Configuration(3))),
            Task.Run(() => service.CreateAsync(Configuration(4, route: ClientTest))));
        Assert.Equal(3, active.GetActiveOptions(1, "GET", Clients).Options.PermitLimit);
        Assert.Equal(4, active.GetActiveOptions(1, "GET", ClientTest).Options.PermitLimit);
    }

    // Test dat verwijderen van een API-key alleen de bijbehorende specifieke configuratie verwijdert.
    [Fact]
    public async Task ForeignKey_DeleteApiKeyRemovesSpecificConfiguration()
    {
        var (_, userId) = await _database.CreateKeyAsync();
        await RateLimitConfigurationAcces.Create(Configuration(3), _database.Path);
        await RateLimitConfigurationAcces.Create(Configuration(2, userId), _database.Path);
        using var connection = DatabaseConnection.CreateConnection(_database.Path);
        await connection.OpenAsync();
        await connection.ExecuteAsync("DELETE FROM UserEndpointPermissions WHERE user_id = @Id", new { Id = userId });
        await connection.ExecuteAsync("DELETE FROM User WHERE user_id = @Id", new { Id = userId });
        var remaining = Assert.Single(await RateLimitConfigurationAcces.GetAll(_database.Path));
        Assert.Null(remaining.UserId);
        Assert.Equal(3, remaining.PermitLimit);
    }

    public void Dispose() => _database.Dispose();
}
