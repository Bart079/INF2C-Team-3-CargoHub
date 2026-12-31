using Project.DataAccess;
using Project.Encryption;

public class PerformanceAccountRoleTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();
    private readonly AccountAcces _accountacces = new(new EncryptionService(new TestKeyProvider()));

    public PerformanceAccountRoleTests()
    {
        AccountAcces.CreateTable(_database.Path);
        UserAcces.CreateTable(_database.Path);
    }

    // Test of de rol van het gekoppelde account bepaalt of een API-key adminrechten heeft.
    [Theory]
    [InlineData("admin", true)]
    [InlineData("user", false)]
    [InlineData("manager", false)]
    [InlineData("root", false)]
    public async Task HasAccountRole_ChecksLinkedAccount(string role, bool expected)
    {
        var account = await _accountacces.Create(new AccountModel
        {
            Role = role, Naam = "Test account", Email = "test@example.com"
        }, _database.Path);
        var key = await UserAcces.Create("Metrics test", account.AccountId, _database.Path);
        var userId = await UserAcces.GetUserId(key, _database.Path);

        Assert.NotNull(userId);
        Assert.Equal(expected, await UserAcces.HasAccountRole(userId.Value, "admin", _database.Path));
    }

    // Test of een onbekende user geen adminrechten krijgt.
    [Fact]
    public async Task HasAccountRole_UnknownUser_ReturnsFalse()
    {
        Assert.False(await UserAcces.HasAccountRole(99999, "admin", _database.Path));
    }

    // Test of een wijziging van de accountrol ook bij de volgende controle wordt gebruikt.
    [Fact]
    public async Task HasAccountRole_UsesCurrentRole()
    {
        var account = await _database.CreateAccount();
        var key = await UserAcces.Create("Metrics test", account.AccountId, _database.Path);
        var userId = await UserAcces.GetUserId(key, _database.Path);
        Assert.NotNull(userId);
        Assert.False(await UserAcces.HasAccountRole(userId.Value, "admin", _database.Path));

        account.Role = "admin";
        Assert.True(await _accountacces.Update(account.AccountId, account, _database.Path));
        Assert.True(await UserAcces.HasAccountRole(userId.Value, "admin", _database.Path));
    }

    public void Dispose() => _database.Dispose();
}
