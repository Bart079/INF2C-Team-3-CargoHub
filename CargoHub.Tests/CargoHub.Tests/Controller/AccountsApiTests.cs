using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

public class AccountsApiTests : IDisposable
{
    private const string Url = "/api/v2/accounts";
    private readonly ApiTestContext _context = new();

    private static AccountModel ValidAccount()
    {
        return new AccountModel
        {
            Role = "user",
            Naam = "Nieuwe Test Account",
            Email = $"account-{Guid.NewGuid():N}@example.com"
        };
    }

    [Fact]
    public async Task GetAll_Returns200()
    {
        await _context.Database.CreateAccount();

        var response = await _context.Client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var accounts =
            await response.Content.ReadFromJsonAsync<List<AccountModel>>();
        Assert.NotNull(accounts);
        Assert.NotEmpty(accounts);
    }

    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var account = await _context.Database.CreateAccount();

        var response = await _context.Client.GetAsync(
            $"{Url}/{account.AccountId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result =
            await response.Content.ReadFromJsonAsync<AccountModel>();
        Assert.NotNull(result);
        Assert.Equal(account.AccountId, result.AccountId);
    }

    [Fact]
    public async Task GetById_Unknown_Returns404()
    {
        var response = await _context.Client.GetAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_Valid_Returns201()
    {
        var response = await _context.Client.PostAsJsonAsync(
            Url, ValidAccount());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created =
            await response.Content.ReadFromJsonAsync<AccountModel>();
        Assert.NotNull(created);
        Assert.True(created.AccountId > 0);
        Assert.NotNull(response.Headers.Location);
    }

    [Theory]
    [InlineData("root")]
    [InlineData("admin")]
    [InlineData("user")]
    [InlineData("manager")]
    public async Task Create_AllowedRole_Returns201(string role)
    {
        var account = ValidAccount();
        account.Role = role;

        var response = await _context.Client.PostAsJsonAsync(Url, account);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created =
            await response.Content.ReadFromJsonAsync<AccountModel>();
        Assert.NotNull(created);
        Assert.Equal(role, created.Role);
    }

    [Fact]
    public async Task Create_UnsupportedRole_Returns400()
    {
        var account = ValidAccount();
        account.Role = "operator";

        var response = await _context.Client.PostAsJsonAsync(Url, account);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_EmptyRole_Returns400()
    {
        var account = ValidAccount();
        account.Role = "";

        var response = await _context.Client.PostAsJsonAsync(Url, account);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidEmail_Returns400()
    {
        var account = ValidAccount();
        account.Email = "ongeldig-emailadres";

        var response = await _context.Client.PostAsJsonAsync(Url, account);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_Existing_Returns200()
    {
        var account = await _context.Database.CreateAccount();
        account.Naam = "Gewijzigd Account";

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{account.AccountId}", account);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var getResponse =
            await _context.Client.GetAsync($"{Url}/{account.AccountId}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var updated =
            await getResponse.Content.ReadFromJsonAsync<AccountModel>();
        Assert.NotNull(updated);
        Assert.Equal("Gewijzigd Account", updated.Naam);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var account = ValidAccount();

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/999999", account);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_InvalidEmail_Returns400()
    {
        var account = await _context.Database.CreateAccount();
        var originalEmail = account.Email;
        account.Email = "ongeldig";

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{account.AccountId}", account);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var getResponse =
            await _context.Client.GetAsync($"{Url}/{account.AccountId}");
        var persisted =
            await getResponse.Content.ReadFromJsonAsync<AccountModel>();
        Assert.NotNull(persisted);
        Assert.Equal(originalEmail, persisted.Email);
    }

    [Fact]
    public async Task Delete_Existing_Returns200()
    {
        var account = await _context.Database.CreateAccount();

        var response = await _context.Client.DeleteAsync(
            $"{Url}/{account.AccountId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var getResponse =
            await _context.Client.GetAsync($"{Url}/{account.AccountId}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var response = await _context.Client.DeleteAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_AccountWithUser_Returns409()
    {
        var response = await _context.Client.DeleteAsync(
            $"{Url}/{_context.AccountId}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        var problem =
            await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(409, problem.Status);
        Assert.Equal("Conflict", problem.Title);
    }

    public void Dispose() => _context.Dispose();
}
