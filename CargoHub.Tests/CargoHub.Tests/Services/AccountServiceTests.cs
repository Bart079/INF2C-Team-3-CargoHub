using Project.DataAccess;
using Project.Encryption;

public class AccountServiceTests
{
    private readonly AccountService _service = new(new AccountAcces(new EncryptionService(new TestKeyProvider())));
    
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
    public async Task Create_EmptyRole_ThrowsArgumentException()
    {
        var account = ValidAccount();
        account.Role = "";

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(account));
    }

    [Fact]
    public async Task Create_UnsupportedRole_ThrowsArgumentException()
    {
        var account = ValidAccount();
        account.Role = "operator";

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(account));
    }

    [Fact]
    public async Task Create_EmptyName_ThrowsArgumentException()
    {
        var account = ValidAccount();
        account.Naam = "";

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(account));
    }

    [Fact]
    public async Task Create_InvalidEmail_ThrowsArgumentException()
    {
        var account = ValidAccount();
        account.Email = "ongeldig-emailadres";

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(account));
    }

    [Fact]
    public async Task GetById_InvalidId_ReturnsNull()
    {
        var result = await _service.GetByIdAsync(-1);

        Assert.Null(result);
    }

    [Fact]
    public async Task Update_InvalidId_ReturnsFalse()
    {
        var result = await _service.UpdateAsync(-1, ValidAccount());

        Assert.False(result);
    }

    [Fact]
    public async Task Delete_InvalidId_ReturnsFalse()
    {
        var result = await _service.DeleteAsync(-1);

        Assert.False(result);
    }

    [Fact]
    public async Task Update_InvalidEmail_ThrowsArgumentException()
    {
        var account = ValidAccount();
        account.Email = "ongeldig";

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.UpdateAsync(1, account));
    }

    [Fact]
    public async Task Update_UnsupportedRole_ThrowsArgumentException()
    {
        var account = ValidAccount();
        account.Role = "operator";

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.UpdateAsync(1, account));
    }
}
