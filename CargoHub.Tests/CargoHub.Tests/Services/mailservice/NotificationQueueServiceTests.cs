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
        var notification = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = 1,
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

    [Fact] //geendubbelemail
    public async Task ProcessQueueAsync_AlreadySentNotification_DoesNotSendAgain()
    {
        //arrange
        var notification = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = 1,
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

    [Fact] //emailversturenfail
    public async Task ProcessQueueAsync_EmailFails_NotificationRemainsUnsent()
    {
        //arrange
        var notification = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = 1,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 20,
            Item_Status = "Transit"
        };

        var savedNotification = await NotificationAcces.Create(notification);

        _fakeEmailService.ShouldFail = true;

        //act, assert
        await Assert.ThrowsAsync<Exception>(
            () => _service.ProcessQueueAsync("test@gmail.com"));

        var result = await NotificationAcces.GetById(savedNotification.ID);

        Assert.False(result!.Is_Sent);
    }

    [Fact] //meerderenotificatiesversturen
    public async Task ProcessQueueAsync_MultiplePendingNotifications_SendsAllEmails()
    {
        //arrange
        var notification1 = new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = 1,
            Detected_At = DateTime.UtcNow,
            Blockage_Duration = 20,
            Item_Status = "Transit"
        };

        var notification2 = new NotificationModel
        {
            ItemType = NotificationItemType.Order,
            Item_ID = 2,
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