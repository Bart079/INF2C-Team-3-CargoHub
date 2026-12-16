using Project.DataAccess;
using Project.Common;

public class OrderService : IOrderService
{
    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        { "pending", "shipped" };

    private void ValidateOrder(OrderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Client_ID);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Customer_PO_Number);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Order_Status);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Warehouse_ID);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Ship_To_Client_ID);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Bill_To_Client_ID);

        if (!AllowedStatuses.TryGetValue(model.Order_Status, out var status))
            throw new ArgumentException("Invalid order status.", nameof(model.Order_Status));

        model.Order_Status = status;
    }

    public async Task<PaginationResponse<OrderModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await OrderAcces.GetAll(pagination); 
    }

    public async Task<OrderModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
        return null;

        return await OrderAcces.GetById(id);
    }
    public async Task<OrderModel> CreateAsync(OrderModel model)
    {
        ValidateOrder(model);

        return await OrderAcces.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, OrderModel model)
    {
        if (id <= 0)
        return false;

        ValidateOrder(model);
        ValidationHelper.ValidateUpdateId(id, model.ID);

        return await OrderAcces.Update(id,model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
        return false;

        return await OrderAcces.Delete(id);
    }

    //checkt niet of ID ongeldig is of dat er geen orders zijn
    public async Task<PaginationResponse<OrderItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
        return PaginationResponse<OrderItemModel>.Empty(pagination); //geeft een lege lijst
        
        return await OrderAcces.GetItems(id, pagination);
    }

    public async Task<bool> UpdateItemsAsync(int id, IEnumerable<OrderItemModel> items)
    {
        if (id <= 0)
            return false;

        ArgumentNullException.ThrowIfNull(items);
        var orderItems = items.ToArray();
        foreach (var item in orderItems)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(item.Item_ID);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(item.Amount);
            ArgumentOutOfRangeException.ThrowIfNegative(item.Unit_Price);
        }

        // De data access transatie controleert de foreign keys en rolt terug bij falen.
        // Een lege collectie wist de order; meerdere regels voor een item blijven ondersteund.
        return await OrderAcces.UpdateItems(id, orderItems);
    }
}
