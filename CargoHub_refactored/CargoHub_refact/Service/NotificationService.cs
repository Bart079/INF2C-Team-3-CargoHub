using Project.DataAccess;

public class NotificationService : INotificationService
{ 
    private void ValidateNotification(NotificationModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (string.IsNullOrWhiteSpace(model.Item_Status))
            throw new ArgumentException("Item Status cannot be null or whitespace.", nameof(model.Item_Status));
        // check if empty 
        // check if null

    }

    public async Task<IEnumerable<NotificationModel>> GetAllAsync()
    {
        return await NotificationAcces.GetAll();
    }

    public async Task<NotificationModel?> GetByIdAsync(int id)
    {
        return await NotificationAcces.GetById(id);
    }


    public async Task<NotificationModel> CreateAsync(NotificationModel model)
    {
        ValidateNotification(model);
        //check of er niet eerder een notification is aangemaakt voor dezelfde itemtype en item
        if (await NotificationAcces.Exists(model.ItemType, model.Item_ID, model.Item_Status))
            throw new InvalidOperationException("A notification for this item already exists.");

        return await NotificationAcces.Create(model);
    }
}
