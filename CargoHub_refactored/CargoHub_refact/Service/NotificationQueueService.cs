using Project.DataAccess;
using Project.Logic.Interfaces;

namespace Project.Logic.Services;

public class NotificationQueueService
{
    private readonly IEmailService _emailService;

    public NotificationQueueService(IEmailService emailService)
    {
        _emailService = emailService;
    }

    public async Task ProcessQueueAsync(string emailperson)
    {
        var pendingNotifications = await NotificationAcces.GetPendingNotifications();

        foreach (var notification in pendingNotifications)
        {
            try
            {
                string subject = $"CargoHub - Blockage detected: {notification.ItemType}";

                (bool Exists, DateTime? UpdatedAt) itemInfo;

                switch (notification.ItemType)
                {
                    case NotificationItemType.Shipment:
                        var shipment = await ShipmentAcces.GetById(notification.Item_ID);
                        itemInfo = (shipment is not null, shipment?.Updated_At);
                        break;

                    case NotificationItemType.Order:
                        var order = await OrderAcces.GetById(notification.Item_ID);
                        itemInfo = (order is not null, order?.Updated_At);
                        break;

                    case NotificationItemType.Transfer:
                        var transfer = await TransferAcces.GetById(notification.Item_ID);
                        itemInfo = (transfer is not null, transfer?.Updated_At);
                        break;

                    default:
                        itemInfo = (false, null);
                        break;
                }

                if (!itemInfo.Exists)
                    continue;

                var updatedAt = itemInfo.UpdatedAt;

                string body = $"""
                    A blockage has been detected in CargoHub.

                    Item type: {notification.ItemType}
                    Item ID: {notification.Item_ID}
                    Status: {notification.Item_Status}
                    Updated at: {updatedAt}
                    Blockage duration: {notification.Blockage_Duration} minutes
                    Detected at: {notification.Detected_At}
                    """;

                await _emailService.SendEmailAsync(emailperson, subject, body);

                NotificationAcces.MarkAsSent(notification.ID);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to send notification {notification.ID}: {ex.Message}");
            }
        }
    }
}