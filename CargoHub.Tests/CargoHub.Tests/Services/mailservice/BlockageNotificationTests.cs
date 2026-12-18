using Dapper;
using Project.DataAccess;
using Project.Logic.Services;
using CargoHub.Tests.Fakes;
using Microsoft.Extensions.Configuration;

public class BlockageNotificationTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();
    private readonly FakeEmailService _fakeEmailService = new();

    private readonly BlockageService _blockageService = new BlockageService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Blockage:CheckFromDate"] = "2026-12-08T00:00:00"
            })
            .Build()
    );

    private NotificationQueueService _queueService;

    public BlockageNotificationTests()
    {
        _database.CreateSchema();
        NotificationAcces.CreateTable(_database.Path);

        _queueService = new NotificationQueueService(_fakeEmailService);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact] // shipment -> statusdatum20min -> blokkade -> notificatie -> verwerking queue -> email -> verstuurd
    public async Task BlockedShipment_DetectedAndProcessed_SendsEmail()
    {
        //arrange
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

        var savedShipment = await ShipmentAcces.Create(shipment);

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
                id = savedShipment.ID
            });

        //act
        await _blockageService.CheckBlockagesAsync();

        await _queueService.ProcessQueueAsync("test@gmail.com");

        //assert
        Assert.Single(_fakeEmailService.SentEmails);

        Assert.Equal(
            "test@gmail.com",
            _fakeEmailService.SentEmails[0].Recipient);

        var notifications = await NotificationAcces.GetAll();

        var notification = Assert.Single(notifications);

        Assert.Equal(NotificationItemType.Shipment, notification.ItemType);
        Assert.Equal(savedShipment.ID, notification.Item_ID);
        Assert.True(notification.Is_Sent);
    }
}