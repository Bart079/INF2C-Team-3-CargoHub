using Dapper;
using Project.DataAccess;

public class UserAccesTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();

    [Fact]
    public void CreateTable_CreatesUserTable()
    {
        UserAcces.CreateTable(_database.Path);

        Assert.True(TableExists());
    }

    [Fact]
    public void ResetDatabase_RecreatesUserTable()
    {
        UserAcces.CreateTable(_database.Path);

        UserAcces.ResetDatabase(_database.Path);

        Assert.True(TableExists());
    }

    [Fact]
    public void DropTable_RemovesUserTable()
    {
        UserAcces.CreateTable(_database.Path);

        UserAcces.DropTable(_database.Path);

        Assert.False(TableExists());
    }
    [Fact]
public async Task Create_ValidAppName_ReturnsApiKey()
{   //arrange user tabel
    AccountAcces.CreateTable(_database.Path);
    UserAcces.CreateTable(_database.Path);
    var account = await _database.CreateAccount();
        //action maakt een apikey
    var apiKey = await UserAcces.Create("TestApp", account.AccountId, _database.Path);
        //assert of apikey wordt teruggegeven & 64 tekens lang (32bytes x 2hexadecimalen)
    Assert.False(string.IsNullOrWhiteSpace(apiKey));
    Assert.Equal(64, apiKey.Length);
    var userId = await UserAcces.GetUserId(apiKey, _database.Path);
    var user = await UserAcces.GetById(userId!.Value, _database.Path);
    Assert.Equal(account.AccountId, user!.AccountId);
}

[Fact]
public async Task GetAccountId_ValidApiKey_ReturnsRelatedAccountId()
{
    AccountAcces.CreateTable(_database.Path);
    UserAcces.CreateTable(_database.Path);
    var account = await _database.CreateAccount();
    var apiKey = await UserAcces.Create(
        "TestApp", account.AccountId, _database.Path);

    var accountId = await UserAcces.GetAccountId(apiKey, _database.Path);

    Assert.Equal(account.AccountId, accountId);
}

[Fact]
public async Task Create_EmptyAppName_ThrowsArgumentException()
{   //arrange tabel
    AccountAcces.CreateTable(_database.Path);
    UserAcces.CreateTable(_database.Path);
    var account = await _database.CreateAccount();
    //action en assert zonder apikey
    await Assert.ThrowsAsync<ArgumentException>(
        () => UserAcces.Create("", account.AccountId, _database.Path));
}

[Fact]
public async Task Create_UnknownAccountId_ThrowsForeignKeyConstraint()
{
    AccountAcces.CreateTable(_database.Path);
    UserAcces.CreateTable(_database.Path);

    await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(
        () => UserAcces.Create("TestApp", 999, _database.Path));
}

[Fact]
public async Task IsValid_ExistingApiKey_ReturnsTrue()
{
    AccountAcces.CreateTable(_database.Path);
    UserAcces.CreateTable(_database.Path);
    var account = await _database.CreateAccount();

    var apiKey = await UserAcces.Create("TestApp", account.AccountId, _database.Path);

    var result = await UserAcces.IsValid(apiKey, _database.Path);

    Assert.True(result);
}

    [Fact]
    public async Task IsValid_InvalidApiKey_ReturnsFalse()
    {   //arrange
        UserAcces.CreateTable(_database.Path);
        //action
        var result = await UserAcces.IsValid("WrongApiKey", _database.Path);
        //assert
        Assert.False(result);
    }

    [Fact]
    public async Task IsValid_EmptyApiKey_ReturnsFalse()
    {   //arrange
        UserAcces.CreateTable(_database.Path);
        //action
        var result = await UserAcces.IsValid("", _database.Path);
        //assert
        Assert.False(result);
    }

    [Fact]
    public async Task IsValid_NullApiKey_ReturnsFalse()
    {   //arrange
        UserAcces.CreateTable(_database.Path);
        //action
        var result = await UserAcces.IsValid(null!, _database.Path);
        //assert
        Assert.False(result);
    }

//extra test of de apikey hashed is in de database -> alleen gebruiker heeft de originele key
    [Fact]
    public async Task Create_StoresHashedApiKey()
    {   //arrange
        AccountAcces.CreateTable(_database.Path);
        UserAcces.CreateTable(_database.Path);

        var account = await _database.CreateAccount();
        var apiKey = await UserAcces.Create("TestApp", account.AccountId, _database.Path);
    //action verbinding en apikeyhash ophalen
        using var connection = DatabaseConnection.CreateConnection(_database.Path);
        await connection.OpenAsync();

        var storedHash = await connection.QuerySingleAsync<string>(
            "SELECT api_key_hash FROM User WHERE app_name = @AppName",
            new { AppName = "TestApp" });
    //assert
        Assert.NotEqual(apiKey, storedHash);
        Assert.Equal(64, storedHash.Length); //SHA-256 en hexstring geeft het 256/4 = 64 tekens
    }  

    private bool TableExists()
    {
        using var connection = DatabaseConnection.CreateConnection(_database.Path);
        connection.Open();
        return connection.ExecuteScalar<bool>(
            "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'User');");
    }

    public void Dispose() => _database.Dispose();
}
