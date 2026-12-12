using System.Net;
using System.Net.Http.Json;
using Dapper;
using Project.DataAccess;

public class ItemApiTests : IDisposable
{
    private const string Url = "/api/v2/items";
    private readonly ApiTestContext _context = new();

    [Fact]
    public async Task GetAll_Returns200()
    {
        var response = await _context.Client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content
            .ReadFromJsonAsync<PaginationResponse<ItemModel>>();
        Assert.NotNull(result);
        Assert.NotNull(result.Items);
    }

    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var item = await _context.Database.CreateItem();

        var response = await _context.Client.GetAsync($"{Url}/{item.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ItemModel>();
        Assert.NotNull(result);
        Assert.Equal(item.ID, result.ID);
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
        var item = await CreateValidItem();

        var response = await _context.Client.PostAsJsonAsync(Url, item);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ItemModel>();
        Assert.NotNull(created);
        Assert.True(created.ID > 0);

        var getResponse = await _context.Client.GetAsync($"{Url}/{created.ID}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }

    [Fact]
    public async Task Update_Existing_Returns204()
    {
        var item = await _context.Database.CreateItem();
        item.Description = "Updated description";

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{item.ID}", item);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await _context.Client.GetAsync($"{Url}/{item.ID}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var updated = await getResponse.Content.ReadFromJsonAsync<ItemModel>();
        Assert.NotNull(updated);
        Assert.Equal("Updated description", updated.Description);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var item = await CreateValidItem();

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/999999", item);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        var item = await _context.Database.CreateItem();

        var response = await _context.Client.DeleteAsync($"{Url}/{item.ID}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var response = await _context.Client.DeleteAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetInventory_ExistingItem_Returns200()
    {
        var item = await _context.Database.CreateItem();

        var response = await _context.Client.GetAsync(
            $"{Url}/{item.ID}/inventory");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content
            .ReadFromJsonAsync<PaginationResponse<InventoryModel>>();
        Assert.NotNull(result);
        Assert.NotNull(result.Items);
    }


    [Fact]
    public async Task GetInventory_PaginationPreservesItemFilterAndUsesStablePages()
    {
        var item = await _context.Database.CreateItem();
        var otherItem = await _context.Database.CreateItem();
        var location = await _context.Database.CreateLocation();

        var inventories = new List<InventoryModel>();

        for (var index = 0; index < 25; index++)
        {
            inventories.Add(
                await _context.Database.CreateInventory(item, location));
        }

        var otherInventory =
            await _context.Database.CreateInventory(otherItem, location);

        using (var connection = DatabaseConnection.CreateConnection())
        {
            await connection.OpenAsync();

            var updates = inventories.Select((inventory, index) => new
            {
                id = inventory.ID,
                updatedAt = new DateTime(2025, 1, 1)
                    .AddDays(index)
                    .ToString("yyyy-MM-dd HH:mm:ss")
            });

            await connection.ExecuteAsync(
                "UPDATE Inventory SET updated_at = @updatedAt WHERE inventory_id = @id",
                updates);

            await connection.ExecuteAsync(
                "UPDATE Inventory SET updated_at = @updatedAt WHERE inventory_id = @id",
                new
                {
                    id = otherInventory.ID,
                    updatedAt = "2025-01-25 00:00:00"
                });
        }

        var firstResponse = await _context.Client.GetAsync(
            $"{Url}/{item.ID}/inventory?page=1&size=20&from=2025-01-01&to=2025-01-25&sort=desc");

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        var firstPageResult = await firstResponse.Content
            .ReadFromJsonAsync<PaginationResponse<InventoryModel>>();

        var secondResponse = await _context.Client.GetAsync(
            $"{Url}/{item.ID}/inventory?page=2&size=20&from=2025-01-01&to=2025-01-25&sort=desc");

        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);

        var secondPageResult = await secondResponse.Content
            .ReadFromJsonAsync<PaginationResponse<InventoryModel>>();

        Assert.NotNull(firstPageResult);
        Assert.NotNull(secondPageResult);
        Assert.Equal(25, firstPageResult.TotalItems);
        Assert.Equal(2, firstPageResult.TotalPages);
        Assert.Equal(25, secondPageResult.TotalItems);
        Assert.Equal(2, secondPageResult.TotalPages);

        var firstPage = firstPageResult.Items.ToList();
        var secondPage = secondPageResult.Items.ToList();

        Assert.Equal(20, firstPage.Count);
        Assert.Equal(5, secondPage.Count);

        Assert.All(firstPage,
            inventory => Assert.Equal(item.ID, inventory.Item_ID));

        Assert.All(secondPage,
            inventory => Assert.Equal(item.ID, inventory.Item_ID));

        Assert.Equal(inventories[24].ID, firstPage[0].ID);
        Assert.Equal(inventories[4].ID, secondPage[0].ID);

        Assert.Empty(firstPage.Select(inventory => inventory.ID)
            .Intersect(secondPage.Select(inventory => inventory.ID)));
    }


    [Fact]
    public async Task GetInventory_UnknownItem_Returns404()
    {
        var response = await _context.Client.GetAsync(
            $"{Url}/999999/inventory");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetInventoryTotals_ExistingItem_Returns200()
    {
        var item = await _context.Database.CreateItem();

        var response = await _context.Client.GetAsync(
            $"{Url}/{item.ID}/inventory/totals");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(
            await response.Content.ReadFromJsonAsync<InventoryTotalsModel>());
    }

    [Fact]
    public async Task GetInventoryTotals_UnknownItem_Returns404()
    {
        var response = await _context.Client.GetAsync(
            $"{Url}/999999/inventory/totals");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<ItemModel> CreateValidItem()
    {
        var item = await _context.Database.CreateItem();
        item.ID = 0;
        item.Code = $"ITEM-{Guid.NewGuid():N}";
        return item;
    }

    [Theory]
    [InlineData("case", "Case")]
    [InlineData("CARTON", "Carton")]
    [InlineData("Pallet", "Pallet")]
    [InlineData("None", "None")]
    public async Task CreateAndUpdate_SupportedPackagingType_NormalizesValue(string type, string expected)
    {
        var item = await CreateValidItem();
        item.Packaging_Type = type;
        var response = await _context.Client.PostAsJsonAsync(Url, item);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = Assert.IsType<ItemModel>(await response.Content.ReadFromJsonAsync<ItemModel>());
        Assert.Equal(expected, created.Packaging_Type);
        created.Packaging_Type = type;
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{created.ID}", created);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        var saved = await _context.Client.GetFromJsonAsync<ItemModel>($"{Url}/{created.ID}");
        Assert.Equal(expected, saved!.Packaging_Type);
    }

    [Fact]
    public async Task CreateAndUpdate_UnknownPackagingType_Returns400()
    {
        var item = await _context.Database.CreateItem();
        item.Packaging_Type = "UnknownPackaging";
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{item.ID}", item);
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
        item.ID = 0;
        var create = await _context.Client.PostAsJsonAsync(Url, item);
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
    }

    [Theory]
    [InlineData(nameof(ItemModel.Min_Purchase_Quantity))]
    [InlineData(nameof(ItemModel.Case_Size))]
    [InlineData(nameof(ItemModel.Order_Multiple))]
    [InlineData(nameof(ItemModel.Item_Line_ID))]
    [InlineData(nameof(ItemModel.Item_Group_ID))]
    public async Task CreateAndUpdate_ZeroRequiredNumber_Returns400(string property)
    {
        var item = await _context.Database.CreateItem();
        switch (property)
        {
            case nameof(ItemModel.Min_Purchase_Quantity): item.Min_Purchase_Quantity = 0; break;
            case nameof(ItemModel.Case_Size): item.Case_Size = 0; break;
            case nameof(ItemModel.Order_Multiple): item.Order_Multiple = 0; break;
            case nameof(ItemModel.Item_Line_ID): item.Item_Line_ID = 0; break;
            case nameof(ItemModel.Item_Group_ID): item.Item_Group_ID = 0; break;
            default: throw new ArgumentOutOfRangeException(nameof(property));
        }

        var update = await _context.Client.PutAsJsonAsync($"{Url}/{item.ID}", item);
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
        item.ID = 0;
        var create = await _context.Client.PostAsJsonAsync(Url, item);
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Update_BodyIdOmittedOrMatching_IsAcceptedButMismatchIsRejected()
    {
        var model = await _context.Database.CreateItem();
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

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task CreateAndUpdate_RequiredSupplierSKU_Returns400(string value)
    {
        var model = await _context.Database.CreateItem();
        model.Supplier_SKU = value;
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{model.ID}", model);
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
        model.ID = 0;
        var create = await _context.Client.PostAsJsonAsync(Url, model);
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
    }

}
