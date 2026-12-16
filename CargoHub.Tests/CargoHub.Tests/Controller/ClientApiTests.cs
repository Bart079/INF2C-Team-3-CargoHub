using System.Net;
using System.Net.Http.Json;
using Dapper;
using Project.DataAccess;
using Microsoft.AspNetCore.Mvc;

public class ClientsApiTests : IDisposable
{
    private const string Url = "/api/v2/clients";

    // Gebruik dezelfde database en API-initialisatie als de andere endpointtests.
    private readonly ApiTestContext _context = new(
        new[] { "clients" }, "CargoHub client API tests", SeedSql);
    private HttpClient _client => _context.Client;

    // Alleen de testdata is specifiek voor deze module. Het schema komt uit AccessTestDatabase.
    private const string SeedSql = """
        INSERT INTO Client (
            client_id, name, address, city, zip_code, province, country,
            contact_name, contact_phone, contact_email
        )
        VALUES (1, 'Bestaande Client', 'Teststraat 1', 'Rotterdam',
            '3011 AA', 'Zuid-Holland', 'Netherlands', 'Test Persoon',
            '0612345678', 'test@example.com');

        INSERT INTO Warehouse (
            warehouse_id, code, name, address, city, zip_code, province,
            country, contact_name, contact_phone, contact_email
        )
        VALUES (1, 'WH-1', 'Test Warehouse', 'Teststraat 1', 'Rotterdam',
            '3011 AA', 'Zuid-Holland', 'Netherlands', 'Test Persoon',
            '0612345678', 'warehouse@example.com');

        INSERT INTO "Order" (
            order_id, client_id, order_date, request_date, reference,
            customer_po_number, order_status, shipping_notes,
            warehouse_id, ship_to_client_id, bill_to_client_id
        )
        VALUES (1, 1, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP,
            'REF001', 'PO001', 'Pending', '', 1, 1, 1);
        """;

    private static ClientModel ValidClient()
    {
        return new ClientModel
        {
            Name = "Nieuwe Test Client",
            Address = "Teststraat 10",
            City = "Rotterdam",
            Zip_Code = "3011 AA",
            Province = "Zuid-Holland",
            Country = "Netherlands",
            Contact_Name = "Test Persoon",
            Contact_Phone = "0612345678",
            Contact_Email = "test@example.com"
        };
    }

    private async Task<ClientModel> CreateClient()
    {
        var response = await _client.PostAsJsonAsync(
            Url, ValidClient());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content
            .ReadFromJsonAsync<ClientModel>();

        return Assert.IsType<ClientModel>(created);
    }

    // TEST 1 - GET alle clients
    [Fact]
    public async Task GetAll_Returns200()
    {
        var response = await _client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content
            .ReadFromJsonAsync<PaginationResponse<ClientModel>>();

        Assert.NotNull(result);
        Assert.NotEmpty(result.Items);
        Assert.Equal(1, result.Page);
        Assert.Equal(1, result.Size);
        Assert.Equal(1, result.TotalItems);
        Assert.Equal(1, result.TotalPages);
    }


    // TEST 2 - GET bestaande client
    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var response = await _client.GetAsync($"{Url}/1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var client = await response.Content
            .ReadFromJsonAsync<ClientModel>();

        Assert.NotNull(client);
        Assert.Equal(1, client.ID);
    }

    // TEST 3 - GET onbekende client
    [Fact]
    public async Task GetById_Unknown_Returns404()
    {
        var response = await _client.GetAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // TEST 4 - GET orders van client
    [Fact]
    public async Task GetOrders_Existing_Returns200()
    {
        var response = await _client.GetAsync($"{Url}/1/orders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content
            .ReadFromJsonAsync<PaginationResponse<OrderModel>>();

        Assert.NotNull(result);
        Assert.Single(result.Items);
        Assert.Equal(1, result.Items.Single().Client_ID);
        Assert.Equal(1, result.Page);
        Assert.Equal(1, result.Size);
        Assert.Equal(1, result.TotalItems);
        Assert.Equal(1, result.TotalPages);
    }

    // TEST 5 - POST nieuwe client
    [Fact]
    public async Task Create_Valid_Returns201()
    {
        var response = await _client.PostAsJsonAsync(
            Url, ValidClient());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content
            .ReadFromJsonAsync<ClientModel>();

        Assert.NotNull(created);
        Assert.True(created.ID > 1);

        // Controleren dat de client echt opgeslagen is.
        var getResponse = await _client.GetAsync(
            $"{Url}/{created.ID}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }

    // TEST 6 - PUT bestaande client
    [Fact]
    public async Task Update_Existing_Returns200()
    {
        var client = await CreateClient();
        client.Name = "Gewijzigde Client";

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{client.ID}", client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // TEST 7 - GET gewijzigde client
    [Fact]
    public async Task Get_UpdatedClient_ReturnsChangedData()
    {
        var client = await CreateClient();
        client.Name = "Gewijzigde Client";

        var updateResponse = await _client.PutAsJsonAsync(
            $"{Url}/{client.ID}", client);

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var response = await _client.GetAsync(
            $"{Url}/{client.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await response.Content
            .ReadFromJsonAsync<ClientModel>();

        Assert.NotNull(updated);
        Assert.Equal("Gewijzigde Client", updated.Name);
    }

    // TEST 8 - DELETE testclient
    [Fact]
    public async Task Delete_Existing_Returns200()
    {
        var client = await CreateClient();

        var response = await _client.DeleteAsync(
            $"{Url}/{client.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // TEST 9 - GET verwijderde client
    [Fact]
    public async Task Get_DeletedClient_Returns404()
    {
        var client = await CreateClient();

        var deleteResponse = await _client.DeleteAsync(
            $"{Url}/{client.ID}");

        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);

        var response = await _client.GetAsync(
            $"{Url}/{client.ID}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content
            .ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.Equal(404, problem.Status);
        Assert.Equal("Not Found", problem.Title);
    }

    // TEST 10 - POST lege naam
    [Fact]
    public async Task Create_EmptyName_Returns400()
    {
        var client = ValidClient();
        client.Name = "";

        var response = await _client.PostAsJsonAsync(Url, client);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // TEST 11 - POST ongeldig e-mailadres
    [Fact]
    public async Task Create_InvalidEmail_Returns400()
    {
        var client = ValidClient();
        client.Contact_Email = "ongeldig-emailadres";

        var response = await _client.PostAsJsonAsync(Url, client);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // TEST 12 - POST ongeldig telefoonnummer
    [Fact]
    public async Task Create_InvalidPhone_Returns400()
    {
        var client = ValidClient();
        client.Contact_Phone = "abc123";

        var response = await _client.PostAsJsonAsync(Url, client);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // TEST 13 - DELETE client met gekoppelde orders
    [Fact]
    public async Task Delete_ClientWithOrders_Returns409()
    {
        var response = await _client.DeleteAsync($"{Url}/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        // Client moet nog bestaan.
        var getResponse = await _client.GetAsync($"{Url}/1");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content
            .ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.Equal(409, problem.Status);
        Assert.Equal("Conflict", problem.Title);
    }

    // TEST 14 - GET orders onbekende client
    [Fact]
    public async Task GetOrders_UnknownClient_Returns404()
    {
        var response = await _client.GetAsync(
            $"{Url}/999999/orders");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // TEST 15 - GET orders Pagination returned geen overlappende pagina's
    [Fact]
    public async Task GetOrders_PaginationReturnsNonOverlappingPages()
    {
        using (var connection = DatabaseConnection.CreateConnection(_context.Database.Path))
        {
            await connection.OpenAsync();

            // Maak 20 extra orders aan.
            // Er bestaat al 1 order in de testdatabase.
            await connection.ExecuteAsync("""
            WITH RECURSIVE numbers(n) AS (
                SELECT 1
                UNION ALL
                SELECT n + 1 FROM numbers WHERE n < 20
            )
            INSERT INTO "Order" (
                client_id, order_date, request_date,
                reference, customer_po_number, order_status,
                shipping_notes, warehouse_id,
                ship_to_client_id, bill_to_client_id
            )
            SELECT
                1, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP,
                'REF-' || n, 'PO-' || n, 'Pending',
                '', 1, 1, 1
            FROM numbers;
            """);
        }

        var firstResponse = await _client.GetAsync(
            $"{Url}/1/orders?page=1&size=20");

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        var firstPage = await firstResponse.Content
            .ReadFromJsonAsync<PaginationResponse<OrderModel>>();

        var secondResponse = await _client.GetAsync(
            $"{Url}/1/orders?page=2&size=20");

        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);

        var secondPage = await secondResponse.Content
            .ReadFromJsonAsync<PaginationResponse<OrderModel>>();

        var noPagingResponse = await _client.GetAsync($"{Url}/1/orders");
        Assert.Equal(HttpStatusCode.OK, noPagingResponse.StatusCode);
        var noPaging = await noPagingResponse.Content
            .ReadFromJsonAsync<PaginationResponse<OrderModel>>();

        var pageOnlyResponse = await _client.GetAsync(
            $"{Url}/1/orders?page=2");
        Assert.Equal(HttpStatusCode.OK, pageOnlyResponse.StatusCode);
        var pageOnly = await pageOnlyResponse.Content
            .ReadFromJsonAsync<PaginationResponse<OrderModel>>();

        var sizeOnlyResponse = await _client.GetAsync(
            $"{Url}/1/orders?size=20");
        Assert.Equal(HttpStatusCode.OK, sizeOnlyResponse.StatusCode);
        var sizeOnly = await sizeOnlyResponse.Content
            .ReadFromJsonAsync<PaginationResponse<OrderModel>>();

        Assert.NotNull(firstPage);
        Assert.NotNull(secondPage);
        Assert.NotNull(noPaging);
        Assert.NotNull(pageOnly);
        Assert.NotNull(sizeOnly);

        // Controleer de metadata.
        Assert.Equal(1, firstPage.Page);
        Assert.Equal(2, secondPage.Page);

        Assert.Equal(20, firstPage.Size);
        Assert.Equal(20, secondPage.Size);

        Assert.Equal(21, firstPage.TotalItems);
        Assert.Equal(21, secondPage.TotalItems);

        Assert.Equal(2, firstPage.TotalPages);
        Assert.Equal(2, secondPage.TotalPages);

        Assert.Equal(1, noPaging.Page);
        Assert.Equal(21, noPaging.Size);
        Assert.Equal(21, noPaging.TotalItems);
        Assert.Equal(1, noPaging.TotalPages);
        Assert.Equal(2, pageOnly.Page);
        Assert.Equal(20, pageOnly.Size);
        Assert.Equal(21, pageOnly.TotalItems);
        Assert.Equal(2, pageOnly.TotalPages);
        Assert.Equal(1, sizeOnly.Page);
        Assert.Equal(20, sizeOnly.Size);
        Assert.Equal(21, sizeOnly.TotalItems);
        Assert.Equal(2, sizeOnly.TotalPages);

        // Controleer de aantallen.
        Assert.Equal(20, firstPage.Items.Count());
        Assert.Single(secondPage.Items);
        Assert.Equal(21, noPaging.Items.Count());
        Assert.Single(pageOnly.Items);
        Assert.Equal(20, sizeOnly.Items.Count());

        // Controleer of alle orders bij client 1 horen.
        Assert.All(firstPage.Items,
            order => Assert.Equal(1, order.Client_ID));

        Assert.All(secondPage.Items,
            order => Assert.Equal(1, order.Client_ID));

        // Controleer of de pagina's geen dubbele orders bevatten.
        Assert.Empty(firstPage.Items.Select(order => order.ID)
            .Intersect(secondPage.Items.Select(order => order.ID)));
    }

    [Fact]
    public async Task GetAll_InvalidPaginationParameters_Returns400()
    {
        foreach (var query in new[]
        {
            "?page=0",
            "?page=-1",
            "?size=19",
            "?size=101"
        })
        {
            var response = await _client.GetAsync($"{Url}{query}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        var validResponse = await _client.GetAsync(
            $"{Url}?page=1&size=20");
        Assert.Equal(HttpStatusCode.OK, validResponse.StatusCode);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Update_BodyIdOmittedOrMatching_IsAcceptedButMismatchIsRejected()
    {
        var model = await CreateClient();
        var id = model.ID;
        model.ID = 0;
        var omitted = await _client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.OK, omitted.StatusCode);

        model.ID = id + 1;
        var mismatch = await _client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);

        model.ID = -1;
        var negative = await _client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);

        model.ID = id;
        var matching = await _client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.OK, matching.StatusCode);
    }

    [Theory]
    [InlineData("+31 (0)6-12345678", true)]
    [InlineData("(010) 123-4567", true)]
    [InlineData("123-45", false)]
    [InlineData("0612345678x", false)]
    public async Task Update_PhoneFormats_AreValidatedConsistently(string phone, bool valid)
    {
        var model = await CreateClient();
        var originalPhone = model.Contact_Phone;
        model.Contact_Phone = phone;
        var response = await _client.PutAsJsonAsync($"{Url}/{model.ID}", model);
        Assert.Equal(valid ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await _client.GetFromJsonAsync<ClientModel>($"{Url}/{model.ID}");
        Assert.NotNull(saved);
        Assert.Equal(valid ? phone : originalPhone, saved.Contact_Phone);
    }

}
