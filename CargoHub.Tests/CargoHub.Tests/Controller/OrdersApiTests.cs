using System.Net;
using System.Net.Http.Json;

public class OrdersApiTests : IDisposable
{
    private const string Url = "/api/v2/orders";
    private readonly ApiTestContext _context = new();

    [Fact]
    public async Task GetAll_Returns200()
    {
        var order = await _context.Database.CreateOrder();

        var response = await _context.Client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var orders =
            await response.Content.ReadFromJsonAsync<PaginationResponse<OrderModel>>();
        Assert.NotNull(orders);
        Assert.Contains(orders.Items, result => result.ID == order.ID);
    }

    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var order = await _context.Database.CreateOrder();

        var response = await _context.Client.GetAsync($"{Url}/{order.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<OrderModel>();
        Assert.NotNull(result);
        Assert.Equal(order.ID, result.ID);
    }

    [Fact]
    public async Task GetById_Unknown_Returns404()
    {
        var response = await _context.Client.GetAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_Returns201WithRouteId()
    {
        var model = await CreateValidOrder();

        var response = await _context.Client.PostAsJsonAsync(Url, model);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<OrderModel>();
        Assert.NotNull(created);
        Assert.True(created.ID > 0);
        Assert.NotNull(response.Headers.Location);
    }

    [Fact]
    public async Task Update_Existing_Returns204()
    {
        var order = await _context.Database.CreateOrder();
        order.Shipping_Notes = "Updated notes";

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{order.ID}", order);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await _context.Client.GetAsync($"{Url}/{order.ID}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var updated = await getResponse.Content.ReadFromJsonAsync<OrderModel>();
        Assert.NotNull(updated);
        Assert.Equal("Updated notes", updated.Shipping_Notes);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var model = await CreateValidOrder();

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/999999", model);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        var order = await _context.Database.CreateOrder();

        var response = await _context.Client.DeleteAsync($"{Url}/{order.ID}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var response = await _context.Client.DeleteAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetItems_Existing_Returns200()
    {
        var order = await _context.Database.CreateOrder();

        var response = await _context.Client.GetAsync(
            $"{Url}/{order.ID}/items");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content
            .ReadFromJsonAsync<PaginationResponse<OrderItemModel>>();
        Assert.NotNull(result);
        Assert.NotNull(result.Items);
    }

    [Fact]
    public async Task GetItems_Unknown_Returns404()
    {
        var response = await _context.Client.GetAsync(
            $"{Url}/999999/items");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateItems_Existing_Returns204()
    {
        var order = await _context.Database.CreateOrder();

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{order.ID}/items", Array.Empty<OrderItemModel>());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task UpdateItems_Unknown_Returns404()
    {
        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/999999/items", Array.Empty<OrderItemModel>());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<OrderModel> CreateValidOrder()
    {
        var order = await _context.Database.CreateOrder();
        order.ID = 0;
        order.Reference = $"ORDER-{Guid.NewGuid():N}";
        return order;
    }

    [Theory]
    [InlineData("Pending", "pending")]
    [InlineData("SHIPPED", "shipped")]
    public async Task CreateAndUpdate_SupportedStatus_NormalizesStatus(string status, string expected)
    {
        var model = await CreateValidOrder();
        model.Order_Status = status;
        var response = await _context.Client.PostAsJsonAsync(Url, model);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = Assert.IsType<OrderModel>(await response.Content.ReadFromJsonAsync<OrderModel>());
        Assert.Equal(expected, created.Order_Status);
        created.Order_Status = status;
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{created.ID}", created);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        var saved = await _context.Client.GetFromJsonAsync<OrderModel>($"{Url}/{created.ID}");
        Assert.Equal(expected, saved!.Order_Status);
    }

    [Fact]
    public async Task Update_UnknownStatus_Returns400()
    {
        var model = await _context.Database.CreateOrder();
        model.Order_Status = "unknown";
        var response = await _context.Client.PutAsJsonAsync($"{Url}/{model.ID}", model);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(-1, 1, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(1, -1, 1)]
    [InlineData(1, 1, -1)]
    public async Task UpdateItems_InvalidNumericValue_Returns400AndKeepsExistingItems(
        int itemId, int amount, int price)
    {
        var order = await _context.Database.CreateOrder();
        var item = await _context.Database.CreateItem();
        var valid = new OrderItemModel(0, order.ID, (int)item.ID, 2, 0m);
        var url = $"{Url}/{order.ID}/items";
        var seed = await _context.Client.PutAsJsonAsync(url, new[] { valid });
        Assert.Equal(HttpStatusCode.NoContent, seed.StatusCode);

        var invalid = new OrderItemModel(0, order.ID,
            itemId == 1 ? (int)item.ID : itemId, amount, price);
        var response = await _context.Client.PutAsJsonAsync(url, new[] { valid, invalid });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var saved = await _context.Client.GetFromJsonAsync<PaginationResponse<OrderItemModel>>(url);
        var savedItem = Assert.Single(saved!.Items);
        Assert.Equal((int)item.ID, savedItem.Item_ID);
        Assert.Equal(2, savedItem.Amount);
        Assert.Equal(0m, savedItem.Unit_Price);
    }

    [Fact]
    public async Task UpdateItems_UnknownItem_Returns409AndRollsBack()
    {
        var order = await _context.Database.CreateOrder();
        var item = await _context.Database.CreateItem();
        var url = $"{Url}/{order.ID}/items";
        var valid = new OrderItemModel(0, order.ID, (int)item.ID, 2, 4m);
        Assert.Equal(HttpStatusCode.NoContent,
            (await _context.Client.PutAsJsonAsync(url, new[] { valid })).StatusCode);

        var response = await _context.Client.PutAsJsonAsync(url, new[]
        {
            new OrderItemModel(0, order.ID, (int)item.ID, 5, 1m),
            new OrderItemModel(0, order.ID, int.MaxValue, 1, 1m)
        });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var saved = await _context.Client.GetFromJsonAsync<PaginationResponse<OrderItemModel>>(url);
        var savedItem = Assert.Single(saved!.Items);
        Assert.Equal((int)item.ID, savedItem.Item_ID);
        Assert.Equal(2, savedItem.Amount);
        Assert.Equal(4m, savedItem.Unit_Price);
    }

    [Theory]
    [InlineData(0, HttpStatusCode.BadRequest)]
    [InlineData(int.MaxValue, HttpStatusCode.Conflict)]
    public async Task CreateAndUpdate_InvalidClientId_ReturnsExpectedStatus(int clientId, HttpStatusCode expected)
    {
        var order = await _context.Database.CreateOrder();
        order.Client_ID = clientId;
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{order.ID}", order);
        Assert.Equal(expected, update.StatusCode);
        order.ID = 0;
        var create = await _context.Client.PostAsJsonAsync(Url, order);
        Assert.Equal(expected, create.StatusCode);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Update_BodyIdOmittedOrMatching_IsAcceptedButMismatchIsRejected()
    {
        var model = await _context.Database.CreateOrder();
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
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task CreateAndUpdate_ShippingNotesAreOptional(string? notes)
    {
        var model = await CreateValidOrder();
        model.Shipping_Notes = notes;
        var response = await _context.Client.PostAsJsonAsync(Url, model);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = Assert.IsType<OrderModel>(await response.Content.ReadFromJsonAsync<OrderModel>());
        created.Shipping_Notes = "Temporary notes";
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{created.ID}", created);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        created.Shipping_Notes = notes;
        update = await _context.Client.PutAsJsonAsync($"{Url}/{created.ID}", created);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        var saved = await _context.Client.GetFromJsonAsync<OrderModel>($"{Url}/{created.ID}");
        Assert.NotNull(saved);
        Assert.Equal(notes, saved.Shipping_Notes);
    }

}
