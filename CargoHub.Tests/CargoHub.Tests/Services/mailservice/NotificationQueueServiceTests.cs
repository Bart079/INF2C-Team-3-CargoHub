using Project.DataAccess;
using Project.Logic.Services;
using CargoHub.Tests.Fakes;

public class NotificationQueueServiceTests : IDisposable
{
    private readonly AccessTestDatabase _database = new();
    private readonly FakeEmailService _fakeEmailService = new();
    private readonly NotificationQueueService _service;

    public NotificationQueueServiceTests()
    {
        _database.CreateSchema();
        NotificationAcces.CreateTable(_database.Path);

        _service = new NotificationQueueService(_fakeEmailService);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact] //sendemail
    public async Task ProcessQueueAsync_PendingNotification_SendsEmail()
    {
        // Arrange
        var shipment = await _database.CreateShipment();

        var notification = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = shipment.ID,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 20,
            Item_Status = "Transit"
        };

        var createdNotification = await NotificationAcces.Create(notification);

        //act
        await _service.ProcessQueueAsync("test@gmail.com");

        //assert
        Assert.Single(_fakeEmailService.SentEmails);

        Assert.Equal(
            "test@gmail.com",
            _fakeEmailService.SentEmails[0].Recipient);

        var savedNotification = await NotificationAcces.GetById(createdNotification.ID);

        Assert.True(savedNotification!.Is_Sent);
    }

    [Fact] //nietversturen
    public async Task ProcessQueueAsync_ResolvedNotification_DoesNotSendEmail()
    {
        //arrange
        var notification = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = 1,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 20,
            Item_Status = "Transit",
            Is_Resolved = true
        };

        await NotificationAcces.Create(notification);

        //act
        await _service.ProcessQueueAsync("test@gmail.com");

        //assert
        Assert.Empty(_fakeEmailService.SentEmails);
    }

    [Fact]
    public async Task ProcessQueueAsync_DeletedNotification_DoesNotSendEmail()
    {
        // Arrange
        var notification = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = 1,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 20,
            Item_Status = "Transit",
            Is_Deleted = true
        };

        await NotificationAcces.Create(notification);

        // Act
        await _service.ProcessQueueAsync("test@gmail.com");

        // Assert
        Assert.Empty(_fakeEmailService.SentEmails);
    }

    [Fact] //geendubbelemail
    public async Task ProcessQueueAsync_AlreadySentNotification_DoesNotSendAgain()
    {
        //arrange
        var shipment = await _database.CreateShipment();

        var notification = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = shipment.ID,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 20,
            Item_Status = "Transit"
        };

        var savedNotification = await NotificationAcces.Create(notification);

        //act
        await _service.ProcessQueueAsync("test@gmail.com");
        await _service.ProcessQueueAsync("test@gmail.com");

        //assert
        Assert.Single(_fakeEmailService.SentEmails);

        var result = await NotificationAcces.GetById(savedNotification.ID);

        Assert.True(result!.Is_Sent);
    }

    [Fact] //emailversturenfail 2e failed niet 
    public async Task ProcessQueueAsync_FirstEmailFails_TheNextGetsSended()
    {
        //arrange
        var shipment = await _database.CreateShipment();
        var order = await _database.CreateOrder();

        var notification1 = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = shipment.ID,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 20,
            Item_Status = "Transit"
        };

        var notification2 = new NotificationModel
        {
            ItemType = NotificationItemType.Order,
            Item_ID = order.ID,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 25,
            Item_Status = "Processing"
        };

        var saved1 = await NotificationAcces.Create(notification1);
        var saved2 = await NotificationAcces.Create(notification2);

        _fakeEmailService.FailOnCall = 1;
        //act
        await _service.ProcessQueueAsync("test@gmail.com");
        //assertt
        Assert.Single(_fakeEmailService.SentEmails);

        var result1 = await NotificationAcces.GetById(saved1.ID);
        var result2 = await NotificationAcces.GetById(saved2.ID);

        Assert.False(result1!.Is_Sent);
        Assert.True(result2!.Is_Sent);

        Assert.Equal(2, _fakeEmailService.SentEmails.Count + 1);
        Assert.Equal("CargoHub - Blockage detected: Order", _fakeEmailService.SentEmails[0].Subject);
    }

    [Fact] //meerderenotificatiesversturen
    public async Task ProcessQueueAsync_MultiplePendingNotifications_SendsAllEmails()
    {
        //arrange
        var shipment = await _database.CreateShipment();
        var order = await _database.CreateOrder();

        var notification1 = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = shipment.ID,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 20,
            Item_Status = "Transit"
        };

        var notification2 = new NotificationModel
        {
            ItemType = NotificationItemType.Order,
            Item_ID = order.ID,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 25,
            Item_Status = "Processing"
        };

        await NotificationAcces.Create(notification1);
        await NotificationAcces.Create(notification2);

        //act
        await _service.ProcessQueueAsync("test@gmail.com");

        //assert
        Assert.Equal(2, _fakeEmailService.SentEmails.Count);

        Assert.All(
            _fakeEmailService.SentEmails,
            email => Assert.Equal("test@gmail.com", email.Recipient));
    }
}