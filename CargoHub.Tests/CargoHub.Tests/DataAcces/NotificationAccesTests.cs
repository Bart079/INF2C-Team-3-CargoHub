using Project.DataAccess;
using Project.DataModels;

namespace CargoHub.Tests.DataAcces;

[Collection("NotificationAcces")]
public class NotificationAccesTests
{
    [Fact]
    public async Task Create_SaveNotificationToDatabase()
    {
        using var database = new TestDatabase();
        database.Initialize();

        var created = await NotificationAcces.Create(CreateNotification());
        var saved = await NotificationAcces.GetById(created.ID);

        Assert.NotNull(saved);
        Assert.Equal(created.ID, saved.ID);
        Assert.Equal(1, saved.Item_ID);
    }

    [Fact]
    public async Task GetAll_ReturnsSavedNotifications()
    {
        using var database = new TestDatabase();
        database.Initialize();
        await NotificationAcces.Create(CreateNotification(1));
        await NotificationAcces.Create(CreateNotification(2));

        var notifications = (await NotificationAcces.GetAll()).ToList();

        Assert.Equal(2, notifications.Count);
        Assert.Contains(notifications, notification => notification.Item_ID == 1);
        Assert.Contains(notifications, notification => notification.Item_ID == 2);
    }
    
    [Fact]
    public async Task GetById_ReturnsSavedNotification()
    {
        using var database = new TestDatabase();
        database.Initialize();
        var created = await NotificationAcces.Create(CreateNotification());

        var saved = await NotificationAcces.GetById(created.ID);

        Assert.NotNull(saved);
        Assert.Equal(created.Item_ID, saved.Item_ID);
        Assert.Equal(created.ItemType, saved.ItemType);
    }

    private static NotificationModel CreateNotification(int itemId = 1)
    {
        return new NotificationModel
        {
            ItemType = NotificationItemType.Shipment,
            Item_ID = itemId,
            Detected_At = new DateTime(2026, 1, 2, 3, 4, 5),
            Blockage_Duration = 50,
            Item_Status = "Blocked",
            Is_Sent = false,
            Is_Resolved = false
        };
    }

        private sealed class TestDatabase : IDisposable
    {
        private readonly string? _previousPath =
            Environment.GetEnvironmentVariable("CARGOHUB_TEST_DB");

        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"notification-tests-{Guid.NewGuid():N}.db");

        public TestDatabase()
        {
            using (File.Create(Path))
            {
            }

            Environment.SetEnvironmentVariable("CARGOHUB_TEST_DB", Path);
        }

        public void Initialize()
        {
            NotificationAcces.CreateTable(Path);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable("CARGOHUB_TEST_DB", _previousPath);
            if (File.Exists(Path))
            {
                File.Delete(Path);
            }
        }
    }
}

[CollectionDefinition("NotificationAcces", DisableParallelization = true)]
public sealed class NotificationAccesCollection
{
}
