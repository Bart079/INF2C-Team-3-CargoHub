public interface INotificationService
{
    Task<IEnumerable<NotificationModel>> GetAllAsync();
    Task<NotificationModel?> GetByIdAsync(int id);
    Task<NotificationModel> CreateAsync(NotificationModel model);
}
