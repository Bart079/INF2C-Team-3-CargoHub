using Project.DataAccess;
using Dapper;
using Microsoft.Extensions.Configuration;

public class BlockageServiceTests : IDisposable
{
    private readonly BlockageService _service = new BlockageService(
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Blockage:CheckFromDate"] = "2026-12-08T00:00:00"
            })
            .Build()
    );

    private readonly AccessTestDatabase _database = new();

    public BlockageServiceTests()
    {
        _database.CreateSchema();
        NotificationAcces.CreateTable(_database.Path);
    }

    public void Dispose() => _database.Dispose();

//---------------------------------SHIPMENTS------------------------------------
    [Fact]
    public async Task CheckBlockages_MoreThanOnePageOfResolvedNotifications_ResolvesAll()
    {
        //arrange
        var shipments = new List<ShipmentModel>();

        for (int i = 0; i < 101; i++)
        {
            var shipment = await CreateStoredShipment();
            shipments.Add(shipment);

            await NotificationAcces.Create(new NotificationModel
            {
                ItemType = NotificationItemType.Shipment,
                Item_ID = shipment.ID,
                Detected_At = DateTime.UtcNow,
                Blockage_Duration = 20,
                Item_Status = "Transit"
            });
        }

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        //shipments krijgen eindstatus
        await connection.ExecuteAsync("""
            UPDATE Shipment
            SET shipment_status = 'Delivered',
                status_updated_at = CURRENT_TIMESTAMP;
            """);

        //act
        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        var shipmentNotifications = notifications.Where(notification =>
            shipments.Any(shipment => shipment.ID == notification.Item_ID));

        Assert.Equal(101, shipmentNotifications.Count());
        Assert.All(shipmentNotifications, notification =>
            Assert.True(notification.Is_Resolved));
    }

    [Fact]
    public async Task CheckBlockages_ShipmentFails_ContinuesNextShipment()
    {
        //arrange
        var firstShipment = await CreateStoredShipment();
        var secondShipment = await CreateStoredShipment();

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE Shipment
            SET status_updated_at = @date;
            """,
            new { date = DateTime.UtcNow.AddMinutes(-20) });

        //maak databasefout bij het aanmaken van notificatie voor de eerste shipment
        await connection.ExecuteAsync($"""
            CREATE TRIGGER FailFirstShipmentNotification
            BEFORE INSERT ON Notification
            WHEN NEW.itemtype = 'Shipment'
            AND NEW.item_id = {firstShipment.ID}
            BEGIN
                SELECT RAISE(ABORT, 'Simulated database error');
            END;
            """);

        //act
        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.DoesNotContain(notifications, notification =>
            notification.Item_ID == firstShipment.ID &&
            notification.ItemType == NotificationItemType.Shipment);

        Assert.Contains(notifications, notification =>
            notification.Item_ID == secondShipment.ID &&
            notification.ItemType == NotificationItemType.Shipment);
    }

    [Fact]
    public async Task CheckBlockage_ShipmentBlocked_CreatesNotification()
    {
    //arrange
    var shipment = await CreateStoredShipment();

    //act
    using var connection = DatabaseConnection.CreateConnection();
    await connection.OpenAsync();

    await connection.ExecuteAsync("""
            UPDATE Shipment
            SET status_updated_at = @date
            WHERE shipment_id = @id;
            """,
        new
        {
            date = DateTime.UtcNow.AddMinutes(-20),
            id = shipment.ID
        });

    await _service.CheckBlockagesAsync();

    //assert
    var notifications = await NotificationAcces.GetAll();

    Assert.Contains(notifications, notification =>
        notification.ItemType == NotificationItemType.Shipment &&
        notification.Item_ID == shipment.ID);
    }

    [Fact]
    public async Task CheckBlockage_ShipmentNotBlockedTooShort_NotCreatingNotification()
    {
        //arrange
        var shipment = await CreateStoredShipment();

        //act
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE Shipment
            SET status_updated_at = @date
            WHERE shipment_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-5),
                id = shipment.ID
            });

        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.DoesNotContain(notifications, notification =>
            notification.ItemType == NotificationItemType.Shipment &&
            notification.Item_ID == shipment.ID);
    }

    [Fact]
    public async Task CheckBlockages_ShipmentStatusChanges_ResolvesNotification()
    {
        //arrange
        var shipment = await CreateStoredShipment();

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        //shipment langer dan 15 minuten geblokkeerd
        await connection.ExecuteAsync("""
            UPDATE Shipment
            SET status_updated_at = @date
            WHERE shipment_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20),
                id = shipment.ID
            });

        //controle maakt een notificatie aan
        await _service.CheckBlockagesAsync();

        //verander status van de shipment
        await connection.ExecuteAsync("""
            UPDATE Shipment
            SET shipment_status = @status,
                status_updated_at = CURRENT_TIMESTAMP
            WHERE shipment_id = @id;
            """,
            new
            {
                status = "Delivered",
                id = shipment.ID
            });

        //act
        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.Contains(notifications, notification =>
            notification.ItemType == NotificationItemType.Shipment &&
            notification.Item_ID == shipment.ID &&
            notification.Is_Resolved);
    }

    [Fact]
    public async Task CheckBlockages_ShipmentAlreadyHasNotification_NoDuplicates()
    {
        //arrange
        var shipment = await CreateStoredShipment();

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE Shipment
            SET status_updated_at = @date
            WHERE shipment_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20),
                id = shipment.ID
            });

        //act
        await _service.CheckBlockagesAsync();
        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        var shipmentNotifications = notifications.Where(notification =>
            notification.ItemType == NotificationItemType.Shipment &&
            notification.Item_ID == shipment.ID &&
            notification.Item_Status == shipment.Shipment_Status &&
            !notification.Is_Resolved);

        Assert.Single(shipmentNotifications);
    }

    [Fact]
    public async Task CheckBlockages_MoreThanOnePageOfShipments_CreatesAllNotifications()
    {
        // Arrange
        var shipments = new List<ShipmentModel>();

        for (int i = 0; i < 101; i++)
        {
            shipments.Add(await CreateStoredShipment());
        }

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE Shipment
            SET status_updated_at = @date;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20)
            });

        // Act
        await _service.CheckBlockagesAsync();

        // Assert
        var notifications = await NotificationAcces.GetAll();

        var shipmentNotifications = notifications.Where(notification =>
            notification.ItemType == NotificationItemType.Shipment &&
            shipments.Any(shipment => shipment.ID == notification.Item_ID));

        Assert.Equal(101, shipmentNotifications.Count());
    }

    private async Task<ShipmentModel> CreateStoredShipment()
    {
        var order = await _database.CreateOrder();

        var shipment = new ShipmentModel
        {
            Order_ID = order.ID,
            Reference = $"SHIP-{Guid.NewGuid():N}",
            Shipment_Date = DateTime.UtcNow,
            Shipment_Type = "Parcel",
            Shipment_Status = "Transit",
            Carrier_Name = "Test Carrier",
            Shipping_Method = "Standard",
            Payment_Type = "Manual"
        };

        return await ShipmentAcces.Create(shipment);
    }

//----------------------------ORDERS---------------------------------------------

    [Fact]
    public async Task CheckBlockage_OrderBlocked_CreatesNotification()
    {
        //arrange
        var order = await _database.CreateOrder();

        //act
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE "Order"
            SET status_updated_at = @date
            WHERE order_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20),
                id = order.ID
            });

        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.Contains(notifications, notification =>
            notification.ItemType == NotificationItemType.Order &&
            notification.Item_ID == order.ID);
    }

    [Fact]
    public async Task CheckBlockage_OrderNotBlockedTooShort_NotCreatingNotification()
    {
        //arrange
        var order = await _database.CreateOrder();

        //act
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE "Order"
            SET status_updated_at = @date
            WHERE order_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-5),
                id = order.ID
            });

        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.DoesNotContain(notifications, notification =>
            notification.ItemType == NotificationItemType.Order &&
            notification.Item_ID == order.ID);
    }

    [Fact]
    public async Task CheckBlockages_OrderStatusChanges_ResolvesNotification()
    {
        //arrange
        var order = await _database.CreateOrder();

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        //order langer dan 15 minuten geblokkeerd
        await connection.ExecuteAsync("""
            UPDATE "Order"
            SET status_updated_at = @date
            WHERE order_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20),
                id = order.ID
            });

        //controle maakt een notificatie aan
        await _service.CheckBlockagesAsync();

        //verander status van de order
        await connection.ExecuteAsync("""
            UPDATE "Order"
            SET order_status = @status,
                status_updated_at = CURRENT_TIMESTAMP
            WHERE order_id = @id;
            """,
            new
            {
                status = "Delivered",
                id = order.ID
            });

        //act
        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.Contains(notifications, notification =>
            notification.ItemType == NotificationItemType.Order &&
            notification.Item_ID == order.ID &&
            notification.Is_Resolved);
    }

    [Fact]
    public async Task CheckBlockages_OrderAlreadyHasNotification_NoDuplicates()
    {
        //arrange
        var order = await _database.CreateOrder();

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE "Order"
            SET status_updated_at = @date
            WHERE order_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20),
                id = order.ID
            });

        //act
        await _service.CheckBlockagesAsync();
        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        var orderNotifications = notifications.Where(notification =>
            notification.ItemType == NotificationItemType.Order &&
            notification.Item_ID == order.ID &&
            notification.Item_Status == order.Order_Status &&
            !notification.Is_Resolved);

        Assert.Single(orderNotifications);
    }

//----------------------------------TRANSFERS----------------------------------------------------------
    [Fact]
    public async Task CheckBlockagesAsync_TransferBlocked_CreatesNotification()
    {
        //arrange
        var transfer = await _database.CreateTransfer();

        //act
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE Transfer
            SET status_updated_at = @date
            WHERE transfer_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20),
                id = transfer.ID
            });

        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.Contains(notifications, notification =>
            notification.ItemType == NotificationItemType.Transfer &&
            notification.Item_ID == transfer.ID);
    }

    [Fact]
    public async Task CheckBlockage_TransferNotBlockedTooShort_NotCreatingNotification()
    {
        //arrange
        var transfer = await _database.CreateTransfer();

        //act
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE Transfer
            SET status_updated_at = @date
            WHERE transfer_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-5),
                id = transfer.ID
            });

        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.DoesNotContain(notifications, notification =>
            notification.ItemType == NotificationItemType.Transfer &&
            notification.Item_ID == transfer.ID);
    }

    [Fact]
    public async Task CheckBlockagesAsync_TransferStatusChanges_ResolvesNotification()
    {
        //arrange
        var transfer = await _database.CreateTransfer();

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        //transfer langer dan 15 minuten geblokkeerd
        await connection.ExecuteAsync("""
            UPDATE Transfer
            SET status_updated_at = @date
            WHERE transfer_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20),
                id = transfer.ID
            });

        //controle maakt een notificatie aan
        await _service.CheckBlockagesAsync();

        //verander status van de transfer
        await connection.ExecuteAsync("""
            UPDATE Transfer
            SET transfer_status = @status,
                status_updated_at = CURRENT_TIMESTAMP
            WHERE transfer_id = @id;
            """,
            new
            {
                status = "Delivered",
                id = transfer.ID
            });

        //act
        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        Assert.Contains(notifications, notification =>
            notification.ItemType == NotificationItemType.Transfer &&
            notification.Item_ID == transfer.ID &&
            notification.Is_Resolved);
    }

    [Fact]
    public async Task CheckBlockages_TransferAlreadyHasNotification_NoDuplicates()
    {
        //arrange
        var transfer = await _database.CreateTransfer();

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        await connection.ExecuteAsync("""
            UPDATE Transfer
            SET status_updated_at = @date
            WHERE transfer_id = @id;
            """,
            new
            {
                date = DateTime.UtcNow.AddMinutes(-20),
                id = transfer.ID
            });

        //act
        await _service.CheckBlockagesAsync();
        await _service.CheckBlockagesAsync();

        //assert
        var notifications = await NotificationAcces.GetAll();

        var transferNotifications = notifications.Where(notification =>
            notification.ItemType == NotificationItemType.Transfer &&
            notification.Item_ID == transfer.ID &&
            notification.Item_Status == transfer.Transfer_Status &&
            !notification.Is_Resolved);

        Assert.Single(transferNotifications);
    }
}