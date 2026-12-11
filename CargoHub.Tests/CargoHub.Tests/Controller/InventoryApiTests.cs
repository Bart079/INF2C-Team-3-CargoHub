using System.Net;
using System.Net.Http.Json;
using Dapper;
using Project.DataAccess;

public class InventoryApiTests : IDisposable
{
    private const string Url = "/api/v2/inventories";
    private readonly ApiTestContext _context = new();

    [Fact]
    public async Task GetAll_Returns200()
    {
        await _context.Database.CreateInventory();

        var response = await _context.Client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var inventories =
            await response.Content.ReadFromJsonAsync<PaginationResponse<InventoryModel>>();
        Assert.NotNull(inventories);
        Assert.Single(inventories.Items);
    }

    [Fact]
    public async Task GetAll_PaginationParametersReturnExpectedPages()
    {
        var item = await _context.Database.CreateItem();
        var location = await _context.Database.CreateLocation();
        for (var index = 0; index < 25; index++)
            await _context.Database.CreateInventory(item, location);

        var allResponse = await _context.Client.GetAsync(Url);
        var allInventories =
            await allResponse.Content.ReadFromJsonAsync<PaginationResponse<InventoryModel>>();

        var firstResponse = await _context.Client.GetAsync(
            $"{Url}?page=1&size=20");
        var firstPage =
            await firstResponse.Content.ReadFromJsonAsync<PaginationResponse<InventoryModel>>();

        var secondResponse = await _context.Client.GetAsync(
            $"{Url}?page=2&size=20");
        var secondPage =
            await secondResponse.Content.ReadFromJsonAsync<PaginationResponse<InventoryModel>>();

        var pageOnlyResponse = await _context.Client.GetAsync(
            $"{Url}?page=2");
        var pageOnly =
            await pageOnlyResponse.Content.ReadFromJsonAsync<PaginationResponse<InventoryModel>>();

        var sizeOnlyResponse = await _context.Client.GetAsync(
            $"{Url}?size=20");
        var sizeOnly =
            await sizeOnlyResponse.Content.ReadFromJsonAsync<PaginationResponse<InventoryModel>>();

        Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, pageOnlyResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sizeOnlyResponse.StatusCode);
        Assert.NotNull(allInventories);
        Assert.NotNull(firstPage);
        Assert.NotNull(secondPage);
        Assert.NotNull(pageOnly);
        Assert.NotNull(sizeOnly);
        Assert.Equal(25, allInventories.Items.Count());
        Assert.Equal(20, firstPage.Items.Count());
        Assert.Equal(5, secondPage.Items.Count());
        Assert.Equal(5, pageOnly.Items.Count());
        Assert.Equal(20, sizeOnly.Items.Count());

        Assert.Equal(1, allInventories.Page);
        Assert.Equal(25, allInventories.Size);
        Assert.Equal(25, allInventories.TotalItems);
        Assert.Equal(1, allInventories.TotalPages);
        Assert.Equal(1, firstPage.Page);
        Assert.Equal(2, secondPage.Page);
        Assert.Equal(20, firstPage.Size);
        Assert.Equal(20, secondPage.Size);
        Assert.Equal(25, firstPage.TotalItems);
        Assert.Equal(25, secondPage.TotalItems);
        Assert.Equal(2, firstPage.TotalPages);
        Assert.Equal(2, secondPage.TotalPages);
        Assert.Equal(2, pageOnly.Page);
        Assert.Equal(20, pageOnly.Size);
        Assert.Equal(25, pageOnly.TotalItems);
        Assert.Equal(2, pageOnly.TotalPages);
        Assert.Equal(1, sizeOnly.Page);
        Assert.Equal(20, sizeOnly.Size);
        Assert.Equal(25, sizeOnly.TotalItems);
        Assert.Equal(2, sizeOnly.TotalPages);

        Assert.Empty(firstPage.Items.Select(inventory => inventory.ID)
            .Intersect(secondPage.Items.Select(inventory => inventory.ID)));
    }

    [Fact]
    public async Task GetAll_FiltersSortsAndPagesByUpdatedAt()
    {
        var item = await _context.Database.CreateItem();
        var location = await _context.Database.CreateLocation();
        var inventories = new List<InventoryModel>();
        for (var index = 0; index < 4; index++)
            inventories.Add(await _context.Database.CreateInventory(item, location));

        using (var connection = DatabaseConnection.CreateConnection())
        {
            await connection.OpenAsync();
            await connection.ExecuteAsync(
                "UPDATE Inventory SET updated_at = @updatedAt WHERE inventory_id = @id",
                new[]
                {
                    new { id = inventories[0].ID, updatedAt = "2025-01-01 23:59:59" },
                    new { id = inventories[1].ID, updatedAt = "2025-06-15 12:00:00" },
                    new { id = inventories[2].ID, updatedAt = "2025-12-31 23:59:59" },
                    new { id = inventories[3].ID, updatedAt = "2026-01-01 00:00:00" }
                });
        }

        async Task<PaginationResponse<InventoryModel>> GetPage(string query)
        {
            var response = await _context.Client.GetAsync($"{Url}{query}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content
                .ReadFromJsonAsync<PaginationResponse<InventoryModel>>())!;
        }

        var fromOnly = await GetPage("?from=2025-01-01");
        var toOnly = await GetPage("?to=2025-12-31");
        var inclusiveRange = await GetPage(
            "?from=2025-01-01&to=2025-12-31");
        var ascending = await GetPage("?sort=asc");
        var descending = await GetPage("?sort=desc");
        var filteredPage = await GetPage(
            "?page=1&size=20&from=2025-01-01&to=2025-12-31&sort=desc");

        Assert.Equal(4, fromOnly.Items.Count());
        Assert.Equal(3, toOnly.Items.Count());
        Assert.Equal(3, inclusiveRange.Items.Count());
        Assert.Equal(inventories.Select(inventory => inventory.ID),
            ascending.Items.Select(inventory => inventory.ID));
        Assert.Equal(inventories.AsEnumerable().Reverse().Select(inventory => inventory.ID),
            descending.Items.Select(inventory => inventory.ID));
        Assert.Equal(3, filteredPage.Items.Count());
        Assert.Equal(3, filteredPage.TotalItems);
        Assert.Equal(1, filteredPage.TotalPages);

        Assert.Equal(
            new[]
            {
                inventories[2].ID,
                inventories[1].ID,
                inventories[0].ID
            },
            filteredPage.Items.Select(inventory => inventory.ID));

        var invalidSort = await _context.Client.GetAsync($"{Url}?sort=random");
        var invalidRange = await _context.Client.GetAsync(
            $"{Url}?from=2025-12-31&to=2025-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, invalidSort.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRange.StatusCode);
    }

    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var inventory = await _context.Database.CreateInventory();

        var response = await _context.Client.GetAsync(
            $"{Url}/{inventory.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<InventoryModel>();
        Assert.NotNull(result);
        Assert.Equal(inventory.ID, result.ID);
    }

    [Fact]
    public async Task GetById_Unknown_Returns404()
    {
        var response = await _context.Client.GetAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_Returns201()
    {
        var item = await _context.Database.CreateItem();
        var location = await _context.Database.CreateLocation();
        var inventory = ValidInventory(checked((int)item.ID), location.ID);

        var response = await _context.Client.PostAsJsonAsync(Url, inventory);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<InventoryModel>();
        Assert.NotNull(created);
        Assert.True(created.ID > 0);
    }

    [Fact]
    public async Task Update_Existing_Returns204()
    {
        var inventory = await _context.Database.CreateInventory();
        inventory.Quantity_On_Hand = 25;

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{inventory.ID}", inventory);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await _context.Client.GetAsync(
            $"{Url}/{inventory.ID}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var updated =
            await getResponse.Content.ReadFromJsonAsync<InventoryModel>();
        Assert.NotNull(updated);
        Assert.Equal(25, updated.Quantity_On_Hand);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var item = await _context.Database.CreateItem();
        var location = await _context.Database.CreateLocation();
        var inventory = ValidInventory(checked((int)item.ID), location.ID);
        inventory.ID = 999999;

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/999999", inventory);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        var inventory = await _context.Database.CreateInventory();

        var response = await _context.Client.DeleteAsync(
            $"{Url}/{inventory.ID}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var response = await _context.Client.DeleteAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateAndUpdate_ZeroQuantities_AreAccepted()
    {
        var item = await _context.Database.CreateItem();
        var location = await _context.Database.CreateLocation();
        var model = new InventoryModel { Item_ID = (int)item.ID, Location_ID = location.ID };
        var response = await _context.Client.PostAsJsonAsync(Url, model);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = Assert.IsType<InventoryModel>(await response.Content.ReadFromJsonAsync<InventoryModel>());
        Assert.Equal(HttpStatusCode.NoContent,
            (await _context.Client.PutAsJsonAsync($"{Url}/{saved.ID}", saved)).StatusCode);
        var updated = await _context.Client.GetFromJsonAsync<InventoryModel>($"{Url}/{saved.ID}");
        Assert.NotNull(updated);
        Assert.Equal(0, updated.Quantity_On_Hand);
        Assert.Equal(0, updated.Quantity_Expected);
        Assert.Equal(0, updated.Quantity_Ordered);
        Assert.Equal(0, updated.Quantity_Allocated);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public async Task CreateAndUpdate_NonPositiveReferenceId_Returns400(int itemId, int locationId)
    {
        var inventory = await _context.Database.CreateInventory();
        if (itemId == 0) inventory.Item_ID = 0;
        if (locationId == 0) inventory.Location_ID = 0;
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{inventory.ID}", inventory);
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
        inventory.ID = 0;
        var create = await _context.Client.PostAsJsonAsync(Url, inventory);
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
    }

    private static InventoryModel ValidInventory(int itemId, int locationId) =>
        new()
        {
            Item_ID = itemId,
            Location_ID = locationId,
            Quantity_On_Hand = 100,
            Quantity_Expected = 50,
            Quantity_Ordered = 25,
            Quantity_Allocated = 75
        };

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Update_BodyIdOmittedOrMatching_IsAcceptedButMismatchIsRejected()
    {
        var model = await _context.Database.CreateInventory();
        var id = model.ID;
        model.ID = 0;
        var omitted = await _context.Client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.NoContent, omitted.StatusCode);

        model.ID = id + 1;
        var mismatch = await _context.Client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);

        model.ID = -1;
        var negative = await _context.Client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);

        model.ID = id;
        var matching = await _context.Client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.NoContent, matching.StatusCode);
    }

}
