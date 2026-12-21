using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Dapper;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Project.DataAccess;
using Project.Encryption;

public class ClientEncryptionTests
{
    private const string Url = "/api/v2/clients";

    private static ClientModel ValidClient() => new()
    {
        Name = "José de Vries",
        Address = "Teststraat 10",
        City = "Rotterdam",
        Zip_Code = "3011 AA",
        Province = "Zuid-Holland",
        Country = "Nederland",
        Contact_Name = "Test Persoon",
        Contact_Phone = "0612345678",
        Contact_Email = "test@example.com"
    };

    [Fact]
    public async Task CreateAndUpdate_EncryptAllFieldsInDatabase_KeepApiReadable()
    {
        using var context = new ApiTestContext(["clients"]);
        var encryption = new EncryptionService(new TestKeyProvider());
        using var factory = context._factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ClientAcces>();
                services.AddSingleton<IEncryptionService>(encryption);
                services.AddScoped<ClientAcces>();
            }));
        using var api = factory.CreateClient();
        api.DefaultRequestHeaders.Add("X-API-KEY", ApiTestKey.ApiKey);

        var input = ValidClient();
        using var response = await api.PostAsJsonAsync(Url, input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ClientModel>();
        Assert.NotNull(created);
        Assert.True(created.ID > 0);
        Assert.Equal(input.Name, created.Name);
        Assert.Equal(input.Contact_Email, created.Contact_Email);
        await CheckStorage(context.Database.Path, created.ID, input, encryption);

        input.Name = "Nieuwe naam";
        input.Contact_Email = "nieuw@example.com";
        using var update = await api.PutAsJsonAsync($"{Url}/{created.ID}", input);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        await CheckStorage(context.Database.Path, created.ID, input, encryption);

        var client = await api.GetFromJsonAsync<ClientModel>($"{Url}/{created.ID}");
        Assert.NotNull(client);
        Assert.Equal(input.Name, client.Name);
        Assert.Equal(input.Contact_Email, client.Contact_Email);
        Assert.Equal(created.Created_At, client.Created_At);

        var page = await api.GetFromJsonAsync<PaginationResponse<ClientModel>>($"{Url}?page=1&size=20");
        Assert.NotNull(page);
        Assert.Equal(1, page.TotalItems);
        Assert.Equal(20, page.Size);
        Assert.Equal(input.Contact_Email, Assert.Single(page.Items).Contact_Email);
    }

    private static async Task CheckStorage(string path, int id, ClientModel input, IEncryptionService encryption)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        var row = await connection.QuerySingleAsync<ClientModel>(
            "SELECT * FROM Client WHERE client_id = @id", new { id });

        void Check(string column, string expected, string stored)
        {
            Assert.NotEqual(expected, stored);
            Assert.Equal(expected, encryption.Decrypt(stored, $"Client.{column}"));
        }

        Check("name", input.Name, row.Name);
        Check("address", input.Address, row.Address);
        Check("city", input.City, row.City);
        Check("zip_code", input.Zip_Code, row.Zip_Code);
        Check("province", input.Province, row.Province);
        Check("country", input.Country, row.Country);
        Check("contact_name", input.Contact_Name, row.Contact_Name);
        Check("contact_phone", input.Contact_Phone, row.Contact_Phone);
        Check("contact_email", input.Contact_Email, row.Contact_Email);
    }

    [Fact]
    public async Task MissingKey_PreventsInsert()
    {
        using var db = new AccessTestDatabase();
        db.CreateSchema();
        var provider = new TestKeyProvider();
        provider.Keys.Clear();
        var clients = new ClientAcces(new EncryptionService(provider));

        await Assert.ThrowsAnyAsync<CryptographicException>(() => clients.Create(ValidClient()));
        using var connection = DatabaseConnection.CreateConnection(db.Path);
        Assert.Equal(0, await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Client"));
    }

    [Fact]
    public async Task Read_RejectsUnencryptedField()
    {
        using var db = new AccessTestDatabase();
        db.CreateSchema();
        var clients = new ClientAcces(new EncryptionService(new TestKeyProvider()));
        var created = await clients.Create(ValidClient());
        using var connection = DatabaseConnection.CreateConnection(db.Path);
        await connection.ExecuteAsync("UPDATE Client SET contact_email = @email WHERE client_id = @id",
            new { email = "plaintext@example.com", id = created.ID });

        await Assert.ThrowsAnyAsync<CryptographicException>(() => clients.GetById(created.ID));
        await Assert.ThrowsAnyAsync<CryptographicException>(() => clients.GetAll());
    }
}
