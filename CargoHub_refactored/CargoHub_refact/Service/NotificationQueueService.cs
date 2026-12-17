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
        var pendingNotifications =
            await NotificationAcces.GetPendingNotifications();

        foreach (var notification in pendingNotifications)
        {
            try
            {
                string subject = $"CargoHub - Blockage detected: {notification.ItemType}";

                string body = $"""
                    A blockage has been detected in CargoHub.

                    Item type: {notification.ItemType}
                    Item ID: {notification.Item_ID}
                    Status: {notification.Item_Status}
                    Blockage duration: {notification.Blockage_Duration} minutes
                    Detected at: {notification.Detected_At}
                    """;

                await _emailService.SendEmailAsync(
                    emailperson,
                    subject,
                    body);

                NotificationAcces.MarkAsSent(notification.ID);        
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to send notification {notification.ID}: {ex.Message}");
            }
        }
    }
}