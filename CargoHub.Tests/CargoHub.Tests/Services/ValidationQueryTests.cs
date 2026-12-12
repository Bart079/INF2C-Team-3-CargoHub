using Project.DataAccess;

public class ValidationQueryTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();

    public ValidationQueryTests() => _database.CreateSchema();

    [Theory]
    [InlineData(nameof(ItemModel.Item_Line_ID))]
    [InlineData(nameof(ItemModel.Item_Group_ID))]
    [InlineData(nameof(ItemModel.Item_Type_ID))]
    [InlineData(nameof(ItemModel.Supplier_ID))]
    public async Task Item_MissingReference_PreservesValidationAndStoredItem(string property)
    {
        var item = await _database.CreateItem();
        var original = await ItemAcces.GetById(item.ID);
        switch (property)
        {
            case nameof(ItemModel.Item_Line_ID): item.Item_Line_ID = 999999; break;
            case nameof(ItemModel.Item_Group_ID): item.Item_Group_ID = 999999; break;
            case nameof(ItemModel.Item_Type_ID): item.Item_Type_ID = 999999; break;
            case nameof(ItemModel.Supplier_ID): item.Supplier_ID = 999999; break;
            default: throw new ArgumentOutOfRangeException(nameof(property));
        }

        var service = new ItemService();
        var create = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(item));
        var update = await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(item.ID, item));
        Assert.Equal(property, create.ParamName);
        Assert.Equal(property, update.ParamName);
        var saved = await ItemAcces.GetById(item.ID);
        Assert.NotNull(original);
        Assert.NotNull(saved);
        Assert.Equal(original.Item_Line_ID, saved.Item_Line_ID);
        Assert.Equal(original.Item_Group_ID, saved.Item_Group_ID);
        Assert.Equal(original.Item_Type_ID, saved.Item_Type_ID);
        Assert.Equal(original.Supplier_ID, saved.Supplier_ID);
    }

    [Theory]
    [InlineData(nameof(InventoryModel.Item_ID))]
    [InlineData(nameof(InventoryModel.Location_ID))]
    public async Task Inventory_MissingReference_PreservesValidationAndStoredInventory(string property)
    {
        var inventory = await _database.CreateInventory();
        var itemId = inventory.Item_ID;
        var locationId = inventory.Location_ID;
        if (property == nameof(InventoryModel.Item_ID))
            inventory.Item_ID = 999999;
        else
            inventory.Location_ID = 999999;

        var service = new InventoryService();
        var create = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(inventory));
        var update = await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(inventory.ID, inventory));
        Assert.Equal(property, create.ParamName);
        Assert.Equal(property, update.ParamName);
        var saved = await InventoryAcces.GetById(inventory.ID);
        Assert.NotNull(saved);
        Assert.Equal(itemId, saved.Item_ID);
        Assert.Equal(locationId, saved.Location_ID);
    }

    [Theory]
    [InlineData(nameof(TransferModel.From_Location_ID))]
    [InlineData(nameof(TransferModel.To_Location_ID))]
    public async Task Transfer_MissingLocation_PreservesValidationAndStoredTransfer(string property)
    {
        var transfer = await _database.CreateTransfer();
        var from = transfer.From_Location_ID;
        var to = transfer.To_Location_ID;
        if (property == nameof(TransferModel.From_Location_ID))
            transfer.From_Location_ID = 999999;
        else
            transfer.To_Location_ID = 999999;

        var service = new TransferService();
        var create = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(transfer));
        var update = await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(transfer.ID, transfer));
        Assert.Equal(property, create.ParamName);
        Assert.Equal(property, update.ParamName);
        var saved = await TransferAcces.GetById(transfer.ID);
        Assert.NotNull(saved);
        Assert.Equal(from, saved.From_Location_ID);
        Assert.Equal(to, saved.To_Location_ID);
    }

    public void Dispose() => _database.Dispose();
}
