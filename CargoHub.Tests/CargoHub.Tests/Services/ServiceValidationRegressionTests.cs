using Project.DataAccess;

public class ServiceValidationRegressionTests
{
    [Fact]
    public async Task Client_GetOrdersForMissingParent_ThrowsKeyNotFoundException()
    {
        using var database = new AccessTestDatabase();
        database.CreateSchema();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => new ClientService(ClientAcces.ForLegacyDatabase()).GetOrdersAsync(1));
    }

    [Fact]
    public async Task ItemGroup_GetItemsForMissingParent_ThrowsKeyNotFoundException()
    {
        using var database = new AccessTestDatabase();
        database.CreateSchema();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => new ItemGroupService().GetItemsAsync(1));
    }

    [Fact]
    public async Task ItemLine_GetItemsForMissingParent_ThrowsKeyNotFoundException()
    {
        using var database = new AccessTestDatabase();
        database.CreateSchema();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => new ItemLineService().GetItemsAsync(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Item_GetByIdWithNonPositiveId_ReturnsNull(int id)
    {
        Assert.Null(await new ItemService().GetByIdAsync(id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Shipment_DeleteAndUpdateOrdersWithNonPositiveId_ReturnFalse(int id)
    {
        var service = new ShipmentService();

        Assert.False(await service.DeleteAsync(id));
        Assert.False(await service.UpdateOrdersAsync(id, new[] { 1 }));
    }

    [Fact]
    public async Task OrderItem_GetItemsForExistingOrder_ReturnsStoredItems()
    {
        using var database = new AccessTestDatabase();
        database.CreateSchema();
        var order = await database.CreateOrder();
        var item = await database.CreateItem();
        var expected = new OrderItemModel(0, order.ID, (int)item.ID, 2, 0m);
        Assert.True(await new OrderService().UpdateItemsAsync(order.ID, new[] { expected }));

        var actual = Assert.Single(await new OrderItemService().GetItemsAsync(order.ID));
        Assert.Equal(expected.Order_ID, actual.Order_ID);
        Assert.Equal(expected.Item_ID, actual.Item_ID);
        Assert.Equal(expected.Amount, actual.Amount);
        Assert.Equal(expected.Unit_Price, actual.Unit_Price);
    }

    [Fact]
    public async Task Transfer_CreateAndUpdateWithSameLocation_RejectsAndPreservesStoredTransfer()
    {
        using var database = new AccessTestDatabase();
        database.CreateSchema();
        var transfer = await database.CreateTransfer();
        var originalDestination = transfer.To_Location_ID;
        transfer.To_Location_ID = transfer.From_Location_ID;
        var service = new TransferService();
        var before = (await service.GetAllAsync()).Items.Count();

        var create = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(transfer));
        var update = await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(transfer.ID, transfer));
        Assert.Equal("From and to location cannot be the same.", create.Message);
        Assert.Equal(create.Message, update.Message);
        Assert.Equal(before, (await service.GetAllAsync()).Items.Count());
        var saved = await service.GetByIdAsync(transfer.ID);
        Assert.NotNull(saved);
        Assert.Equal(originalDestination, saved.To_Location_ID);
    }

    [Fact]
    public async Task Transfer_CommitWithCombinedAmountAboveIntMax_RollsBack()
    {
        using var database = new AccessTestDatabase();
        database.CreateSchema();
        var transfer = await database.CreateTransfer();
        var item = await database.CreateItem();
        var itemId = (int)item.ID;
        await database.AddTransferItem(transfer.ID, itemId, int.MaxValue);
        await database.AddTransferItem(transfer.ID, itemId, 1);
        var first = await InventoryAcces.Create(new InventoryModel
        {
            Item_ID = itemId,
            Location_ID = transfer.From_Location_ID,
            Quantity_On_Hand = int.MaxValue
        });
        var second = await InventoryAcces.Create(new InventoryModel
        {
            Item_ID = itemId,
            Location_ID = transfer.From_Location_ID,
            Quantity_On_Hand = 1
        });
        var service = new TransferService();

        Assert.False(await service.CommitAsync(transfer.ID));
        var saved = await service.GetByIdAsync(transfer.ID);
        Assert.NotNull(saved);
        Assert.Equal(transfer.Transfer_Status, saved.Transfer_Status);
        Assert.Equal(int.MaxValue, (await InventoryAcces.GetById(first.ID))!.Quantity_On_Hand);
        Assert.Equal(1, (await InventoryAcces.GetById(second.ID))!.Quantity_On_Hand);
        Assert.DoesNotContain((await InventoryAcces.GetByItemId(item.ID)).Items,
            inventory => inventory.Location_ID == transfer.To_Location_ID);
    }
}
