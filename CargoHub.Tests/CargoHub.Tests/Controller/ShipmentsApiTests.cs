using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;

public class ShipmentsApiTests : IDisposable
{
    private const string Url = "/api/v2/shipments";

    // Gebruik dezelfde database en API-initialisatie als de andere endpointtests.
    private readonly ApiTestContext _context = new(
        new[] { "shipments" }, "CargoHub shipment API tests", SeedSql);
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
            'REF001', 'PO001', 'Pending', '', 1, 1, 1),
            (2, 1, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP,
            'REF002', 'PO002', 'Pending', '', 1, 1, 1);

        INSERT INTO Location (location_id, warehouse_id, code, name)
        VALUES (1, 1, 'LOC-1', 'Test Location');

        INSERT INTO Supplier (
            supplier_id, code, name, address, city, zip_code, province,
            country, contact_name, phone_number, reference
        )
        VALUES (1, 'SUP-1', 'Test Supplier', 'Teststraat 1', 'Rotterdam',
            '3011 AA', 'Zuid-Holland', 'Netherlands', 'Test Persoon',
            '0612345678', 'SUP-REF');

        INSERT INTO Item_line (item_line_id, name, description)
        VALUES (1, 'Test Line', 'Test description');
        INSERT INTO Item_group (item_group_id, name, description)
        VALUES (1, 'Test Group', 'Test description');
        INSERT INTO Item_type (item_type_id, name, description)
        VALUES (1, 'Test Type', 'Test description');

        INSERT INTO Item (
            item_id, code, description, barcode, model_number, commodity_code,
            unit_weight, item_line_id, item_group_id, item_type_id,
            min_purchase_quantity, case_size, packaging_type, order_multiple,
            supplier_id, supplier_sku
        )
        VALUES (1, 'ITEM-1', 'Test Item', '123456789', 'MODEL-1', 123,
            1.25, 1, 1, 1, 1, 1, 'Carton', 1, 1, 'SUP-SKU-1');

        INSERT INTO Shipment (
            shipment_id, order_id, reference, shipment_date,
            shipment_type, shipment_status, carrier_name,
            shipping_method, payment_type
        )
        VALUES (1, 1, 'SHIP001', '2026-01-15',
            'Outgoing', 'Scheduled', 'Test Carrier', 'Standard', 'Manual');

        INSERT INTO Shipment_item (shipment_item_id, shipment_id, item_id, amount)
        VALUES (1, 1, 1, 2);

        INSERT INTO Inventory (
            item_id, location_id, quantity_on_hand, quantity_expected,
            quantity_ordered, quantity_allocated
        )
        VALUES (1, 1, 10, 0, 2, 0);
        """;

    private static ShipmentModel ValidShipment()
    {
        return new ShipmentModel
        {
            Order_ID = 1,
            Reference = "SHIP002",
            Shipment_Date = new DateTime(2026, 1, 15),
            Shipment_Type = "Outgoing",
            Shipment_Status = "Scheduled",
            Carrier_Name = "Test Carrier",
            Shipping_Method = "Standard",
            Payment_Type = "Manual"
        };
    }

    private async Task<ShipmentModel> CreateShipment()
    {
        var response = await _client.PostAsJsonAsync(
            Url, ValidShipment());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content
            .ReadFromJsonAsync<ShipmentModel>();

        return Assert.IsType<ShipmentModel>(created);
    }

    // TEST 1 - GET alle shipments
    [Fact]
    public async Task GetAll_Returns200()
    {
        var response = await _client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var shipments = await response.Content
            .ReadFromJsonAsync<PaginationResponse<ShipmentModel>>();

        Assert.NotNull(shipments);
        Assert.NotEmpty(shipments.Items);
    }

    // TEST 2 - GET bestaande shipment
    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var response = await _client.GetAsync($"{Url}/1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var shipment = await response.Content
            .ReadFromJsonAsync<ShipmentModel>();

        Assert.NotNull(shipment);
        Assert.Equal(1, shipment.ID);
    }

    // TEST 3 - GET onbekende shipment
    [Fact]
    public async Task GetById_Unknown_Returns404()
    {
        var response = await _client.GetAsync($"{Url}/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // TEST 4 - GET orders van shipment
    [Fact]
    public async Task GetOrders_Existing_Returns200()
    {
        var response = await _client.GetAsync($"{Url}/1/orders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var orders = await response.Content
            .ReadFromJsonAsync<PaginationResponse<int>>();

        Assert.NotNull(orders);
        Assert.Single(orders.Items);
        Assert.Equal(1, orders.Items.Single());
    }

    // TEST 5 - GET items van shipment
    [Fact]
    public async Task GetItems_Existing_Returns200()
    {
        var response = await _client.GetAsync($"{Url}/1/items");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var items = await response.Content
            .ReadFromJsonAsync<PaginationResponse<ShipmentItemModel>>();

        Assert.NotNull(items);
        Assert.Single(items.Items);
        Assert.Equal(1, items.Items.Single().Item_ID);
        Assert.Equal(2, items.Items.Single().Amount);
    }

    // TEST 6 - POST nieuwe shipment
    [Fact]
    public async Task Create_Valid_Returns201()
    {
        var response = await _client.PostAsJsonAsync(
            Url, ValidShipment());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content
            .ReadFromJsonAsync<ShipmentModel>();

        Assert.NotNull(created);
        Assert.True(created.ID > 1);

        // Controleren dat de shipment echt opgeslagen is.
        var getResponse = await _client.GetAsync(
            $"{Url}/{created.ID}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }

    // TEST 7 - PUT bestaande shipment
    [Fact]
    public async Task Update_Existing_Returns204()
    {
        var shipment = await CreateShipment();
        shipment.Reference = "SHIP-UPDATED";

        var response = await _client.PutAsJsonAsync(
            $"{Url}/{shipment.ID}", shipment);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // TEST 8 - GET gewijzigde shipment
    [Fact]
    public async Task Get_UpdatedShipment_ReturnsChangedData()
    {
        var shipment = await CreateShipment();
        shipment.Reference = "SHIP-UPDATED";

        var updateResponse = await _client.PutAsJsonAsync(
            $"{Url}/{shipment.ID}", shipment);

        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        var response = await _client.GetAsync(
            $"{Url}/{shipment.ID}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await response.Content
            .ReadFromJsonAsync<ShipmentModel>();

        Assert.NotNull(updated);
        Assert.Equal("SHIP-UPDATED", updated.Reference);
    }

    // TEST 9 - PUT order van shipment
    [Fact]
    public async Task UpdateOrders_Existing_Returns204()
    {
        var response = await _client.PutAsJsonAsync(
            $"{Url}/1/orders", new[] { 2 });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var getResponse = await _client.GetAsync($"{Url}/1/orders");
        var orders = await getResponse.Content
            .ReadFromJsonAsync<PaginationResponse<int>>();

        Assert.NotNull(orders);
        Assert.Equal(new[] { 2 }, orders.Items);
    }

    // TEST 10 - PUT items van shipment
    [Fact]
    public async Task UpdateItems_Existing_Returns204()
    {
        var items = new[]
        {
            new ShipmentItemModel(0, 1, 1, 4)
        };

        var response = await _client.PutAsJsonAsync(
            $"{Url}/1/items", items);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var getResponse = await _client.GetAsync($"{Url}/1/items");
        var updatedItems = await getResponse.Content
            .ReadFromJsonAsync<PaginationResponse<ShipmentItemModel>>();

        Assert.NotNull(updatedItems);
        Assert.Single(updatedItems.Items);
        Assert.Equal(4, updatedItems.Items.Single().Amount);
    }

    // TEST 11 - DELETE shipment zonder gekoppelde items
    [Fact]
    public async Task Delete_Existing_Returns204()
    {
        var shipment = await CreateShipment();

        var response = await _client.DeleteAsync(
            $"{Url}/{shipment.ID}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // TEST 12 - DELETE shipment met gekoppelde items
    [Fact]
    public async Task Delete_ShipmentWithItems_Returns409()
    {
        var response = await _client.DeleteAsync($"{Url}/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        // Shipment moet nog bestaan.
        var getResponse = await _client.GetAsync($"{Url}/1");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }

    // TEST 13 - GET orders van onbekende shipment
    [Fact]
    public async Task GetOrders_UnknownShipment_Returns404()
    {
        var response = await _client.GetAsync(
            $"{Url}/999999/orders");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // TEST 14 - GET items van onbekende shipment
    [Fact]
    public async Task GetItems_UnknownShipment_Returns404()
    {
        var response = await _client.GetAsync(
            $"{Url}/999999/items");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
    // POST shipment met ongeldige status
    [Fact]
    public async Task Create_InvalidShipmentStatus_Returns400()
    {
        // Arrange
        var shipment = ValidShipment();
        shipment.Shipment_Status = "InvalidStatus";

        // Act
        var response = await _client.PostAsJsonAsync(Url, shipment);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content
            .ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Equal("Bad Request", problem.Title);
        Assert.Contains("Invalid shipment status", problem.Detail);
    }

    [Theory]
    [InlineData("incoming", "delivered", "freight", "manual", "Incoming", "Delivered", "Freight", "Manual")]
    [InlineData("OUTGOING", "TRANSIT", "overnight", "automated", "Outgoing", "Transit", "Overnight", "Automated")]
    public async Task CreateAndUpdate_SupportedOptions_NormalizesValues(
        string type, string status, string method, string payment,
        string expectedType, string expectedStatus, string expectedMethod, string expectedPayment)
    {
        var model = ValidShipment();
        model.Shipment_Type = type;
        model.Shipment_Status = status;
        model.Shipping_Method = method;
        model.Payment_Type = payment;
        var response = await _client.PostAsJsonAsync(Url, model);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = Assert.IsType<ShipmentModel>(await response.Content.ReadFromJsonAsync<ShipmentModel>());
        Assert.Equal(expectedType, created.Shipment_Type);
        Assert.Equal(expectedStatus, created.Shipment_Status);
        Assert.Equal(expectedMethod, created.Shipping_Method);
        Assert.Equal(expectedPayment, created.Payment_Type);
        created.Shipment_Type = type;
        created.Shipment_Status = status;
        created.Shipping_Method = method;
        created.Payment_Type = payment;
        var update = await _client.PutAsJsonAsync($"{Url}/{created.ID}", created);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        var saved = await _client.GetFromJsonAsync<ShipmentModel>($"{Url}/{created.ID}");
        Assert.Equal(expectedType, saved!.Shipment_Type);
        Assert.Equal(expectedStatus, saved.Shipment_Status);
        Assert.Equal(expectedMethod, saved.Shipping_Method);
        Assert.Equal(expectedPayment, saved.Payment_Type);
    }

    [Fact]
    public async Task CreateAndUpdate_UnknownShipmentType_Returns400()
    {
        var created = await CreateShipment();
        created.Shipment_Type = "UnknownType";
        var update = await _client.PutAsJsonAsync($"{Url}/{created.ID}", created);
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
        created.ID = 0;
        var create = await _client.PostAsJsonAsync(Url, created);
        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
    }

    [Theory]
    [InlineData(0, HttpStatusCode.BadRequest)]
    [InlineData(int.MaxValue, HttpStatusCode.Conflict)]
    public async Task CreateAndUpdate_InvalidOrderId_ReturnsExpectedStatus(int orderId, HttpStatusCode expected)
    {
        var model = ValidShipment();
        model.Order_ID = orderId;
        var create = await _client.PostAsJsonAsync(Url, model);
        Assert.Equal(expected, create.StatusCode);
        model.ID = 1;
        var update = await _client.PutAsJsonAsync($"{Url}/1", model);
        Assert.Equal(expected, update.StatusCode);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Update_BodyIdOmittedOrMatching_IsAcceptedButMismatchIsRejected()
    {
        var model = await CreateShipment();
        var id = model.ID;
        model.ID = 0;
        var omitted = await _client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.NoContent, omitted.StatusCode);

        model.ID = id + 1;
        var mismatch = await _client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);

        model.ID = -1;
        var negative = await _client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);

        model.ID = id;
        var matching = await _client.PutAsJsonAsync($"{Url}/{id}", model);
        Assert.Equal(HttpStatusCode.NoContent, matching.StatusCode);
    }

}
