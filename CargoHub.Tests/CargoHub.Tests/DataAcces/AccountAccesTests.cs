using Microsoft.Data.Sqlite;
using Project.DataAccess;
using Project.Encryption;

public class AccountAccesTests : IDisposable
{
    private readonly string _dbPath;
    private readonly string? _previousDbPath;

    private readonly AccountAcces _accountAcces;

    public AccountAccesTests()
    {
        _accountAcces = AccountAcces.ForLegacyDatabase();

        _previousDbPath =
            Environment.GetEnvironmentVariable("CARGOHUB_TEST_DB");

        _dbPath = Path.Combine(
            Path.GetTempPath(),
            $"cargohub-account-test-{Guid.NewGuid():N}.db");

        using (File.Create(_dbPath)) { }

        Environment.SetEnvironmentVariable("CARGOHUB_TEST_DB", _dbPath);
        AccountAcces.CreateTable(_dbPath);
    }

    private static AccountModel ValidAccount()
    {
        return new AccountModel
        {
            Role = "admin",
            Naam = "Test Account",
            Email = "test@example.com"
        };
    }

    [Fact]
    public async Task GetAll_ReturnsAccounts()
    {
        await _accountAcces.Create(ValidAccount(), _dbPath);

        var accounts = await _accountAcces.GetAll(_dbPath);

        Assert.Single(accounts);
    }

    [Fact]
    public async Task GetById_ExistingAccount_ReturnsAccount()
    {
        var created = await _accountAcces.Create(ValidAccount(), _dbPath);

        var account = await _accountAcces.GetById(created.AccountId, _dbPath);

        Assert.NotNull(account);
        Assert.Equal(created.AccountId, account.AccountId);
        Assert.Equal("Test Account", account.Naam);
    }

    [Fact]
    public async Task GetById_UnknownAccount_ReturnsNull()
    {
        var account = await _accountAcces.GetById(999999, _dbPath);

        Assert.Null(account);
    }

    [Fact]
    public async Task GetRoleById_DoesNotRequireDecryptingAccount()
    {
        var encryptedAccounts = new AccountAcces(
            new EncryptionService(new TestKeyProvider()));
        var created = await encryptedAccounts.Create(
            ValidAccount(),
            _dbPath);

        var role = await _accountAcces.GetRoleById(
            created.AccountId,
            _dbPath);

        Assert.Equal("admin", role);
    }

    [Fact]
    public async Task Create_AddsAccountToDatabase()
    {
        var model = ValidAccount();

        var created = await _accountAcces.Create(model, _dbPath);

        Assert.True(created.AccountId > 0);

        var stored = await _accountAcces.GetById(created.AccountId, _dbPath);

        Assert.NotNull(stored);
        Assert.Equal(model.Role, stored.Role);
        Assert.Equal(model.Naam, stored.Naam);
        Assert.Equal(model.Email, stored.Email);
    }

    [Fact]
    public async Task Update_ChangesAccount()
    {
        var account = await _accountAcces.Create(ValidAccount(), _dbPath);
        account.Naam = "Gewijzigd Account";

        var updated = await _accountAcces.Update(
            account.AccountId, account, _dbPath);

        Assert.True(updated);

        var stored = await _accountAcces.GetById(account.AccountId, _dbPath);

        Assert.NotNull(stored);
        Assert.Equal("Gewijzigd Account", stored.Naam);
    }

    [Fact]
    public async Task Update_UnknownAccount_ReturnsFalse()
    {
        var updated = await _accountAcces.Update(
            999999, ValidAccount(), _dbPath);

        Assert.False(updated);
    }

    [Fact]
    public async Task Delete_RemovesAccount()
    {
        var account = await _accountAcces.Create(ValidAccount(), _dbPath);

        var deleted = await _accountAcces.Delete(account.AccountId, _dbPath);

        Assert.True(deleted);
        Assert.Null(await _accountAcces.GetById(account.AccountId, _dbPath));
    }

    [Fact]
    public async Task Delete_UnknownAccount_ReturnsFalse()
    {
        var deleted = await _accountAcces.Delete(999999, _dbPath);

        Assert.False(deleted);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(
            "CARGOHUB_TEST_DB", _previousDbPath);

        SqliteConnection.ClearAllPools();

        if (File.Exists(_dbPath))
            File.Delete(_dbPath);
    }
}
