using System.Net;
using System.Net.Http.Json;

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
            await response.Content.ReadFromJsonAsync<List<InventoryModel>>();
        Assert.NotNull(inventories);
        Assert.Single(inventories);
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
            await allResponse.Content.ReadFromJsonAsync<List<InventoryModel>>();

        var firstResponse = await _context.Client.GetAsync(
            $"{Url}?page=1&size=20");
        var firstPage =
            await firstResponse.Content.ReadFromJsonAsync<List<InventoryModel>>();

        var secondResponse = await _context.Client.GetAsync(
            $"{Url}?page=2&size=20");
        var secondPage =
            await secondResponse.Content.ReadFromJsonAsync<List<InventoryModel>>();

        var pageOnlyResponse = await _context.Client.GetAsync(
            $"{Url}?page=2");
        var pageOnly =
            await pageOnlyResponse.Content.ReadFromJsonAsync<List<InventoryModel>>();

        var sizeOnlyResponse = await _context.Client.GetAsync(
            $"{Url}?size=7");
        var sizeOnly =
            await sizeOnlyResponse.Content.ReadFromJsonAsync<List<InventoryModel>>();

        Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, pageOnlyResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sizeOnlyResponse.StatusCode);
        Assert.Equal(25, allInventories?.Count);
        Assert.Equal(20, firstPage?.Count);
        Assert.Equal(5, secondPage?.Count);
        Assert.Equal(5, pageOnly?.Count);
        Assert.Equal(7, sizeOnly?.Count);
        Assert.Empty(firstPage!.Select(inventory => inventory.ID)
            .Intersect(secondPage!.Select(inventory => inventory.ID)));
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
}
