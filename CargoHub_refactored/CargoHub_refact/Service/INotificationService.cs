public interface INotificationService
{
    Task<IEnumerable<NotificationModel>> GetAllAsync();
    Task<NotificationModel?> GetByIdAsync(long id);
    Task<NotificationModel> CreateAsync(NotificationModel model);
}
