using Dapper;
using Microsoft.Data.Sqlite;
using Project.DataAccess;

public class UserEndpointPermissionAccesTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();

    [Fact]
    public void CreateTable_CreatesPermissionTable()
    {
        AccountAcces.CreateTable(_database.Path);
        UserAcces.CreateTable(_database.Path);

        UserEndpointPermissionAcces.CreateTable(_database.Path);

        Assert.True(TableExists());
    }

    [Fact]
    public void ResetDatabase_RecreatesPermissionTable()
    {
        AccountAcces.CreateTable(_database.Path);
        UserAcces.CreateTable(_database.Path);
        UserEndpointPermissionAcces.CreateTable(_database.Path);

        UserEndpointPermissionAcces.ResetDatabase(_database.Path);

        Assert.True(TableExists());
    }

    [Fact]
    public void DropTable_RemovesPermissionTable()
    {
        AccountAcces.CreateTable(_database.Path);
        UserAcces.CreateTable(_database.Path);
        UserEndpointPermissionAcces.CreateTable(_database.Path);

        UserEndpointPermissionAcces.DropTable(_database.Path);

        Assert.False(TableExists());
    }

    [Fact]
    public async Task Grant_ExistingApiKeyUser_HasPermission()
    {
        AccountAcces.CreateTable(_database.Path);
        UserAcces.CreateTable(_database.Path);
        UserEndpointPermissionAcces.CreateTable(_database.Path);
        var account = await _database.CreateAccount();
        var apiKey = await UserAcces.Create(
            "Test app", account.AccountId, _database.Path);
        var userId = await UserAcces.GetUserId(apiKey, _database.Path);

        await UserEndpointPermissionAcces.Grant(
            userId!.Value, "items", "get", _database.Path);

        var hasPermission = await UserEndpointPermissionAcces.HasPermission(
            userId.Value, "items", "get", _database.Path);

        Assert.True(hasPermission);
    }

    [Fact]
    public async Task Grant_UnknownApiKeyUser_ThrowsForeignKeyConstraint()
    {
        AccountAcces.CreateTable(_database.Path);
        UserAcces.CreateTable(_database.Path);
        UserEndpointPermissionAcces.CreateTable(_database.Path);

        await Assert.ThrowsAsync<SqliteException>(
            () => UserEndpointPermissionAcces.Grant(
                999999, "items", "get", _database.Path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GrantIfMissing_WithoutResource_ThrowsArgumentException(
        string resource)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => UserEndpointPermissionAcces.GrantIfMissing(
                1, resource, "get", _database.Path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GrantIfMissing_WithoutAction_ThrowsArgumentException(
        string action)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => UserEndpointPermissionAcces.GrantIfMissing(
                1, "items", action, _database.Path));
    }

    private bool TableExists()
    {
        using var connection = DatabaseConnection.CreateConnection(_database.Path);
        connection.Open();
        return connection.ExecuteScalar<bool>(
            "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'UserEndpointPermissions');");
    }

    public void Dispose() => _database.Dispose();
}
