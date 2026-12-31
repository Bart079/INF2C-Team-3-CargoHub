using Dapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Project.DataAccess;
using Project.Encryption;

public sealed class ApiTestContext : IDisposable
{
    private static readonly string[] DefaultResources =
    {
        "accounts", "clients", "inventories", "item_groups", "item_lines",
        "items", "item_types", "locations", "orders", "shipments",
        "suppliers", "transfers", "warehouses"
    };

    public AccessTestDatabase Database { get; } = new();
    public WebApplicationFactory<Program> _factory { get; }
    public HttpClient Client { get; }
    public int AccountId { get; }
    public int UserId { get; }

    public ApiTestContext(bool grantAllPermissions = true)
        : this(grantAllPermissions ? DefaultResources : Array.Empty<string>())
    {
    }

    // Geef specifieke resources en eventuele testdata mee voor een endpointtest.
    public ApiTestContext(string[] resources, string appName = "CargoHub API tests",
        string? seedSql = null)
    {
        Database.CreateSchema();
        ApiTestKey.Register(appName)
            .GetAwaiter()
            .GetResult();
        AccountId = UserAcces.GetAccountId(ApiTestKey.ApiKey)
            .GetAwaiter()
            .GetResult()!.Value;
        UserId = UserAcces.GetUserId(ApiTestKey.ApiKey)
            .GetAwaiter()
            .GetResult()!.Value;

        if (resources.Length > 0 || seedSql is not null)
        {
            using var connection = DatabaseConnection.CreateConnection(Database.Path);
            connection.Open();
            using var transaction = connection.BeginTransaction();

            // Voeg de testdata en permissions samen toe voordat de API start.
            if (seedSql is not null)
                connection.Execute(seedSql, transaction: transaction);

            if (resources.Length > 0)
            {
                const string sql = """
                    INSERT INTO UserEndpointPermissions (user_id, resource, action)
                    VALUES (@UserId, @Resource, @Action);
                    """;
                var actions = new[] { "get", "post", "put", "delete" };
                var permissions = from resource in resources
                                  from action in actions
                                  select new { UserId, Resource = resource, Action = action };
                connection.Execute(sql, permissions, transaction);
            }

            transaction.Commit();
        }

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IEncryptionKeyProvider>();
                    services.AddSingleton<IEncryptionKeyProvider, TestKeyProvider>();
                    services.RemoveAll<ClientAcces>();
                    services.AddScoped(_ => ClientAcces.ForLegacyDatabase());
                });
            });
        Client = _factory.CreateClient();
        Client.DefaultRequestHeaders.Add("X-API-KEY", ApiTestKey.ApiKey);
    }

    public void Dispose()
    {
        Client.Dispose();
        _factory.Dispose();
        Database.Dispose();
    }
}
