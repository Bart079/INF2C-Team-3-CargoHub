namespace Project.DataAccess;
using Microsoft.Data.Sqlite;

public static class NotificationAcces
{
    private static string _Table = "Notification";

    public static void CreateTable(string path)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                notification_id INTEGER PRIMARY KEY AUTOINCREMENT,
                itemtype TEXT NOT NULL,
                item_id INTEGER NOT NULL,
                detected_at DATETIME NOT NULL,
                blockage_duration INTEGER NOT NULL,
                item_status TEXT NOT NULL,
                is_sent INTEGER NOT NULL DEFAULT 0,
                is_resolved INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0
            );";

        using (var connection = DatabaseConnection.CreateConnection(path))
        {
            connection.Open();
            connection.Execute(sql);
        }
    }

    public static void DropTable(string path)
    {
        string sql = $"DROP TABLE IF EXISTS {_Table}";
        using (var connection = DatabaseConnection.CreateConnection(path))
        {
            connection.Open();
            connection.Execute(sql);
            connection.Execute("VACUUM;");
        }
    }

    public static void ResetDatabase(string path)
    {
        DropTable(path);
        CreateTable(path);
    }

    public static async Task<IEnumerable<NotificationModel>> GetAll()
    {
        const string sql = @"
            SELECT
                notification_id AS ID,
                itemtype AS ItemType,
                item_id AS Item_ID,
                detected_at AS Detected_At,
                blockage_duration AS Blockage_Duration,
                item_status AS Item_Status,
                is_sent AS Is_Sent,
                is_resolved AS Is_Resolved,
                is_deleted AS Is_Deleted
            FROM Notification;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var notificationModels = new List<NotificationModel>();
        foreach (var notification in await connection.QueryAsync<NotificationDto>(sql))
        {
            if (!Enum.TryParse<NotificationItemType>(
                notification.ItemType, out var itemType))
            {
                throw new InvalidOperationException(
                    $"Invalid notification item type: {notification.ItemType}");
            }
        var notificationModel = new NotificationModel
        {
            ID = notification.ID,
            ItemType = itemType,
            Item_ID = notification.Item_ID,
            Detected_At = notification.Detected_At,
            Blockage_Duration = notification.Blockage_Duration,
            Item_Status = notification.Item_Status,
            Is_Sent = notification.Is_Sent,
            Is_Resolved = notification.Is_Resolved,
            Is_Deleted = notification.Is_Deleted
        };
        notificationModels.Add(notificationModel);
        }
        return notificationModels;
    }

    public static async Task<IEnumerable<NotificationModel>> GetPendingNotifications()
    {
        const string sql = """
            SELECT
                notification_id AS ID,
                itemtype AS ItemType,
                item_id AS Item_ID,
                detected_at AS Detected_At,
                blockage_duration AS Blockage_Duration,
                item_status AS Item_Status,
                is_sent AS Is_Sent,
                is_resolved AS Is_Resolved,
                is_deleted AS Is_Deleted
            FROM Notification
            WHERE is_sent = 0
            AND is_resolved = 0
            AND is_deleted = 0;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var notifications = await connection.QueryAsync<NotificationDto>(sql);

        return notifications.Select(notification =>
        {
            if (!Enum.TryParse<NotificationItemType>(
                notification.ItemType, out var itemType))
            {
                throw new InvalidOperationException(
                    $"Invalid notification item type: {notification.ItemType}");
            }

            return new NotificationModel
            {
                ID = notification.ID,
                ItemType = itemType,
                Item_ID = notification.Item_ID,
                Detected_At = notification.Detected_At,
                Blockage_Duration = notification.Blockage_Duration,
                Item_Status = notification.Item_Status,
                Is_Sent = notification.Is_Sent,
                Is_Resolved = notification.Is_Resolved,
                Is_Deleted = notification.Is_Deleted
            };
        });
    }

    public static async Task<NotificationModel?> GetById(int id)
    {
        const string sql = 
        """
            SELECT
                notification_id AS ID,
                itemtype AS ItemType,
                item_id AS Item_ID,
                detected_at AS Detected_At,
                blockage_duration AS Blockage_Duration,
                item_status AS Item_Status,
                is_sent AS Is_Sent,
                is_resolved AS Is_Resolved,
                is_deleted AS Is_Deleted
            FROM Notification
            WHERE notification_id = @id;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var notificationDto = await connection.QueryFirstOrDefaultAsync<NotificationDto>(sql, new { id });
        if (notificationDto == null)
            return null;

        if (!Enum.TryParse<NotificationItemType>(
            notificationDto.ItemType, out var itemType))
        {
            throw new InvalidOperationException(
                $"Invalid notification item type: {notificationDto.ItemType}");
        }

        return new NotificationModel
        {
            ID = notificationDto.ID,
            ItemType = itemType,
            Item_ID = notificationDto.Item_ID,
            Detected_At = notificationDto.Detected_At,
            Blockage_Duration = notificationDto.Blockage_Duration,
            Item_Status = notificationDto.Item_Status,
            Is_Sent = notificationDto.Is_Sent,
            Is_Resolved = notificationDto.Is_Resolved,
            Is_Deleted = notificationDto.Is_Deleted
        };
    }

    public static async Task<NotificationModel> Create(NotificationModel notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        const string sql = """
            INSERT INTO "Notification" (
                itemtype, item_id, detected_at, blockage_duration,
                item_status, is_sent, is_resolved, is_deleted
            )
            VALUES (
                @ItemType, @Item_ID, @Detected_At, @Blockage_Duration,
                @Item_Status, @Is_Sent, @Is_Resolved, @Is_Deleted
            );
            SELECT last_insert_rowid();
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var id = await connection.QuerySingleAsync<int>(sql, new
        {
            ItemType = notification.ItemType.ToString(),
            Item_ID = notification.Item_ID,
            Detected_At = notification.Detected_At,
            Blockage_Duration = notification.Blockage_Duration,
            Item_Status = notification.Item_Status,
            Is_Sent = notification.Is_Sent,
            Is_Resolved = notification.Is_Resolved,
            Is_Deleted = notification.Is_Deleted
        });
        return await GetById(id)
            ?? throw new InvalidOperationException("Created notification could not be retrieved.");
    }
    public static async Task<bool> Exists(NotificationItemType itemType, int itemId, string itemStatus)
    {
        const string sql = """
            SELECT EXISTS(
                SELECT 1 FROM Notification
                WHERE itemtype = @itemType 
                AND item_id = @itemId
                AND is_resolved = 0
                AND is_deleted = 0
                AND item_status = @itemStatus
            )
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryFirstOrDefaultAsync<bool>(sql, new { itemType = itemType.ToString(), itemId, itemStatus });
    }

    public static async Task Resolve(NotificationItemType itemType,int itemId)
    {
        const string sql = """
            UPDATE Notification
            SET is_resolved = 1
            WHERE itemtype = @itemType 
            AND item_id = @itemId
            AND is_resolved = 0;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        await connection.ExecuteAsync(sql, new { itemType = itemType.ToString(), itemId });
    }

    public static async Task<NotificationModel?> GetActiveNotification(NotificationItemType itemType, int itemId)
    {
        const string sql = """
            SELECT
                notification_id AS ID,
                itemtype AS ItemType,
                item_id AS Item_ID,
                detected_at AS Detected_At,
                blockage_duration AS Blockage_Duration,
                item_status AS Item_Status,
                is_sent AS Is_Sent,
                is_resolved AS Is_Resolved,
                is_deleted AS Is_Deleted
            FROM Notification
            WHERE item_id = @itemId
            AND itemtype = @itemType
            AND is_resolved = 0
            AND is_deleted = 0;
            """;

    using var connection = DatabaseConnection.CreateConnection();
    await connection.OpenAsync();
    var notificationDto = await connection.QueryFirstOrDefaultAsync<NotificationDto>(sql, new { itemType = itemType.ToString(), itemId });
    if (notificationDto == null)
    return null;

    if (!Enum.TryParse<NotificationItemType>(notificationDto.ItemType, out var parseditemtype))
        {
            throw new InvalidOperationException(
                $"Invalid notification item type: {notificationDto.ItemType}");
        }

        return new NotificationModel
        {
            ID = notificationDto.ID,
            ItemType = parseditemtype,
            Item_ID = notificationDto.Item_ID,
            Detected_At = notificationDto.Detected_At,
            Blockage_Duration = notificationDto.Blockage_Duration,
            Item_Status = notificationDto.Item_Status,
            Is_Sent = notificationDto.Is_Sent,
            Is_Resolved = notificationDto.Is_Resolved,
            Is_Deleted = notificationDto.Is_Deleted
        };
    }

    public static void MarkAsSent(int id)
    {
        const string sql = 
        """
            UPDATE Notification
            SET is_sent = 1
            WHERE notification_id = @id;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        connection.Open();

        connection.Execute(sql, new { id });
    }

    public static async Task MarkAsDeleted(NotificationItemType itemType, int itemId, SqliteConnection connection, SqliteTransaction transaction)
    {
        const string sql = 
        """
            UPDATE Notification
            SET is_deleted = 1
            WHERE itemtype = @itemType
            AND item_id = @itemId
            AND is_deleted = 0;
            """;

        await connection.ExecuteAsync(
            sql,
            new { itemType = itemType.ToString(), itemId },
            transaction);
    }
}