using System.Net;
using System.Net.Http.Json;

public class TransfersApiTests : IDisposable
{
    private const string Url = "/api/v2/transfers";
    private readonly ApiTestContext _context = new();

    [Fact]
    public async Task GetAll_Returns200()
    {
        var transfer = await _context.Database.CreateTransfer();

        var response = await _context.Client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var transfers =
            await response.Content.ReadFromJsonAsync<PaginationResponse<TransferModel>>();
        Assert.NotNull(transfers);
        Assert.Contains(transfers.Items, result => result.ID == transfer.ID);
    }

    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var transfer = await _context.Database.CreateTransfer();

        var response = await _context.Client.GetAsync(
            $"{Url}/{transfer.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<TransferModel>();
        Assert.NotNull(result);
        Assert.Equal(transfer.ID, result.ID);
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
        var model = await CreateValidTransfer();

        var response = await _context.Client.PostAsJsonAsync(Url, model);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TransferModel>();
        Assert.NotNull(created);
        Assert.True(created.ID > 0);
        Assert.NotNull(response.Headers.Location);
    }

    [Fact]
    public async Task Update_Existing_Returns204()
    {
        var transfer = await _context.Database.CreateTransfer();
        transfer.Reference = "TRANSFER-UPDATED";

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{transfer.ID}", transfer);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await _context.Client.GetAsync(
            $"{Url}/{transfer.ID}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var updated = await getResponse.Content.ReadFromJsonAsync<TransferModel>();
        Assert.NotNull(updated);
        Assert.Equal("TRANSFER-UPDATED", updated.Reference);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var model = await CreateValidTransfer();

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/999999", model);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        var transfer = await _context.Database.CreateTransfer();

        var response = await _context.Client.DeleteAsync(
            $"{Url}/{transfer.ID}");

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
        var transfer = await _context.Database.CreateTransfer();

        var response = await _context.Client.GetAsync(
            $"{Url}/{transfer.ID}/items");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(
            await response.Content.ReadFromJsonAsync<PaginationResponse<TransferItemModel>>());
    }

    [Fact]
    public async Task GetItems_Unknown_Returns404()
    {
        var response = await _context.Client.GetAsync(
            $"{Url}/999999/items");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Commit_Successful_Returns204()
    {
        var transfer = await _context.Database.CreateTransfer();
        var item = await _context.Database.CreateItem();
        var sourceLocation = await Project.DataAccess.LocationAcces.GetById(
            transfer.From_Location_ID);
        Assert.NotNull(sourceLocation);
        await _context.Database.CreateInventory(item, sourceLocation);
        await _context.Database.AddTransferItem(
            transfer.ID, checked((int)item.ID), 4);

        var response = await _context.Client.PostAsync(
            $"{Url}/{transfer.ID}/commit", content: null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Commit_Unsuccessful_Returns404()
    {
        var response = await _context.Client.PostAsync(
            $"{Url}/999999/commit", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<TransferModel> CreateValidTransfer()
    {
        var transfer = await _context.Database.CreateTransfer();
        transfer.ID = 0;
        transfer.Reference = $"TRANSFER-{Guid.NewGuid():N}";
        return transfer;
    }

    [Theory]
    [InlineData("string")]
    [InlineData("Processed")]
    public async Task Create_InvalidInitialStatus_Returns400(string status)
    {
        var model = await CreateValidTransfer();
        model.Transfer_Status = status;
        var response = await _context.Client.PostAsJsonAsync(Url, model);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_UnknownStatus_Returns400AndPreservesStatus()
    {
        var model = await _context.Database.CreateTransfer();
        model.Transfer_Status = "string";
        var response = await _context.Client.PutAsJsonAsync($"{Url}/{model.ID}", model);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await _context.Client.GetFromJsonAsync<TransferModel>($"{Url}/{model.ID}");
        Assert.Equal("Scheduled", saved!.Transfer_Status);
    }

    [Fact]
    public async Task CreateAndUpdate_ScheduledStatus_NormalizesStatus()
    {
        var model = await CreateValidTransfer();
        model.Transfer_Status = "ScHeDuLeD";
        var response = await _context.Client.PostAsJsonAsync(Url, model);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = Assert.IsType<TransferModel>(await response.Content.ReadFromJsonAsync<TransferModel>());
        Assert.Equal("scheduled", created.Transfer_Status);
        created.Transfer_Status = "Scheduled";
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{created.ID}", created);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        var saved = await _context.Client.GetFromJsonAsync<TransferModel>($"{Url}/{created.ID}");
        Assert.Equal("scheduled", saved!.Transfer_Status);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Update_BodyIdOmittedOrMatching_IsAcceptedButMismatchIsRejected()
    {
        var model = await _context.Database.CreateTransfer();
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
