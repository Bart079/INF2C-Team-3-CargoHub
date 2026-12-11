using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

public class LocationsApiTests : IDisposable
{
    private const string Url = "/api/v2/locations";
    private readonly ApiTestContext _context = new();

    [Fact]
    public async Task GetAll_Returns200()
    {
        var location = await _context.Database.CreateLocation();

        var response = await _context.Client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var locations =
            await response.Content.ReadFromJsonAsync<PaginationResponse<LocationModel>>();
        Assert.NotNull(locations);
        Assert.Contains(locations.Items, result => result.ID == location.ID);
    }

    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var location = await _context.Database.CreateLocation();

        var response = await _context.Client.GetAsync(
            $"{Url}/{location.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<LocationModel>();
        Assert.NotNull(result);
        Assert.Equal(location.ID, result.ID);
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
        var warehouse = await _context.Database.CreateWarehouse();
        var model = ValidModel(warehouse.ID);

        var response = await _context.Client.PostAsJsonAsync(Url, model);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<LocationModel>();
        Assert.NotNull(created);
        Assert.True(created.ID > 0);
        Assert.NotNull(response.Headers.Location);
    }

    [Fact]
    public async Task Update_Existing_Returns204()
    {
        var location = await _context.Database.CreateLocation();
        location.Name = "Updated location";

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{location.ID}", location);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await _context.Client.GetAsync(
            $"{Url}/{location.ID}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var updated = await getResponse.Content.ReadFromJsonAsync<LocationModel>();
        Assert.NotNull(updated);
        Assert.Equal("Updated location", updated.Name);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var warehouse = await _context.Database.CreateWarehouse();

        var model = ValidModel(warehouse.ID);
        model.ID = 999999;

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/999999", model);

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

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        var location = await _context.Database.CreateLocation();

        var response = await _context.Client.DeleteAsync(
            $"{Url}/{location.ID}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var response = await _context.Client.DeleteAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static LocationModel ValidModel(int warehouseId) =>
        new()
        {
            Warehouse_ID = warehouseId,
            Code = $"LOC-{Guid.NewGuid():N}",
            Name = "Test location"
        };

    [Theory]
    [InlineData(0, HttpStatusCode.BadRequest)]
    [InlineData(int.MaxValue, HttpStatusCode.Conflict)]
    public async Task CreateAndUpdate_InvalidWarehouseId_ReturnsExpectedStatus(int warehouseId, HttpStatusCode expected)
    {
        var location = await _context.Database.CreateLocation();
        location.Warehouse_ID = warehouseId;
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{location.ID}", location);
        Assert.Equal(expected, update.StatusCode);
        location.ID = 0;
        var create = await _context.Client.PostAsJsonAsync(Url, location);
        Assert.Equal(expected, create.StatusCode);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Update_BodyIdOmittedOrMatching_IsAcceptedButMismatchIsRejected()
    {
        var model = await _context.Database.CreateLocation();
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
