using System.Net;
using System.Net.Http.Json;

public class SupplierApiTests : IDisposable
{
    private const string Url = "/api/v2/suppliers";
    private readonly ApiTestContext _context = new();

    [Fact]
    public async Task GetAll_Returns200()
    {
        var supplier = await _context.Database.CreateSupplier();

        var response = await _context.Client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var suppliers =
            await response.Content.ReadFromJsonAsync<PaginationResponse<SupplierModel>>();
        Assert.NotNull(suppliers);
        Assert.Contains(suppliers.Items, result => result.ID == supplier.ID);
    }

    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var supplier = await _context.Database.CreateSupplier();

        var response = await _context.Client.GetAsync(
            $"{Url}/{supplier.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<SupplierModel>();
        Assert.NotNull(result);
        Assert.Equal(supplier.ID, result.ID);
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
        var response = await _context.Client.PostAsJsonAsync(
            Url, ValidSupplier());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<SupplierModel>();
        Assert.NotNull(created);
        Assert.True(created.ID > 0);
        Assert.NotNull(response.Headers.Location);
    }

    [Fact]
    public async Task Update_Existing_Returns204()
    {
        var supplier = await _context.Database.CreateSupplier();
        supplier.Name = "Updated supplier";

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/{supplier.ID}", supplier);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var getResponse = await _context.Client.GetAsync(
            $"{Url}/{supplier.ID}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var updated =
            await getResponse.Content.ReadFromJsonAsync<SupplierModel>();
        Assert.NotNull(updated);
        Assert.Equal("Updated supplier", updated.Name);
    }

    [Fact]
    public async Task Update_Unknown_Returns404()
    {
        var supplier = ValidSupplier();
        supplier.ID = 999999;

        var response = await _context.Client.PutAsJsonAsync(
            $"{Url}/999999", supplier);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        var supplier = await _context.Database.CreateSupplier();

        var response = await _context.Client.DeleteAsync(
            $"{Url}/{supplier.ID}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var response = await _context.Client.DeleteAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetItems_ExistingSupplier_Returns200()
    {
        var supplier = await _context.Database.CreateSupplier();
        var item = await _context.Database.CreateItem();

        var response = await _context.Client.GetAsync(
            $"{Url}/{supplier.ID}/items");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content
            .ReadFromJsonAsync<PaginationResponse<ItemModel>>();
        Assert.NotNull(result);
        Assert.Contains(result.Items, matchingItem => matchingItem.ID == item.ID);
    }

    [Fact]
    public async Task GetItems_UnknownSupplier_Returns404()
    {
        var response = await _context.Client.GetAsync(
            $"{Url}/999999/items");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static SupplierModel ValidSupplier() =>
        new()
        {
            Code = $"SUP-{Guid.NewGuid():N}",
            Name = "Test Supplier",
            Address = "Teststraat 10",
            City = "Rotterdam",
            Zip_Code = "3011 AA",
            Province = "Zuid-Holland",
            Country = "Netherlands",
            Contact_Name = "Test Persoon",
            Phone_Number = "0612345678",
            Reference = $"REF-{Guid.NewGuid():N}"
        };

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Update_BodyIdOmittedOrMatching_IsAcceptedButMismatchIsRejected()
    {
        var model = await _context.Database.CreateSupplier();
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
    [InlineData("+31 (0)6-12345678", true)]
    [InlineData("(010) 123-4567", true)]
    [InlineData("123-45", false)]
    [InlineData("0612345678x", false)]
    public async Task Update_PhoneFormats_AreValidatedConsistently(string phone, bool valid)
    {
        var model = await _context.Database.CreateSupplier();
        var originalPhone = model.Phone_Number;
        model.Phone_Number = phone;
        var response = await _context.Client.PutAsJsonAsync($"{Url}/{model.ID}", model);
        Assert.Equal(valid ? HttpStatusCode.NoContent : HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await _context.Client.GetFromJsonAsync<SupplierModel>($"{Url}/{model.ID}");
        Assert.NotNull(saved);
        Assert.Equal(valid ? phone : originalPhone, saved.Phone_Number);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task CreateAndUpdate_RequiredReference_Returns400(string value)
    {
        var model = await _context.Database.CreateSupplier();
        model.Reference = value;
        var update = await _context.Client.PutAsJsonAsync($"{Url}/{model.ID}", model);
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
        model.ID = 0;
        var create = await _context.Client.PostAsJsonAsync(Url, model);
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
    }

}
