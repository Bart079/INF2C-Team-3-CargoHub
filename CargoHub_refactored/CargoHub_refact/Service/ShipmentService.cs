using Project.DataAccess;

public class ShipmentService : IShipmentService
{
    private static readonly HashSet<string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        { "Scheduled", "Transit", "Delivered" };
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
        { "Incoming", "Outgoing" };
    private static readonly HashSet<string> AllowedShippingMethods = new(StringComparer.OrdinalIgnoreCase)
        { "Standard", "Express", "Freight", "Overnight" };
    private static readonly HashSet<string> AllowedPaymentTypes = new(StringComparer.OrdinalIgnoreCase)
        { "Automated", "Manual" };

    private void ValidateShipment(ShipmentModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentOutOfRangeException.ThrowIfNegative(model.ID);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Reference);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Order_ID);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Shipment_Type);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Shipment_Status);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Carrier_Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Shipping_Method);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Payment_Type);

        if (!AllowedStatuses.TryGetValue(model.Shipment_Status, out var status))
            throw new ArgumentException("Invalid shipment status.", nameof(model.Shipment_Status));
        if (!AllowedTypes.TryGetValue(model.Shipment_Type, out var type))
            throw new ArgumentException("Invalid shipment type.", nameof(model.Shipment_Type));
        if (!AllowedShippingMethods.TryGetValue(model.Shipping_Method, out var method))
            throw new ArgumentException("Invalid shipping method.", nameof(model.Shipping_Method));
        if (!AllowedPaymentTypes.TryGetValue(model.Payment_Type, out var payment))
            throw new ArgumentException("Invalid payment type.", nameof(model.Payment_Type));

        model.Shipment_Status = status;
        model.Shipment_Type = type;
        model.Shipping_Method = method;
        model.Payment_Type = payment;
    }

    public async Task<PaginationResponse<ShipmentModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await ShipmentAcces.GetAll(pagination);
    }

    public async Task<ShipmentModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
            return null;

        return await ShipmentAcces.GetById(id);
    }

    public async Task<ShipmentModel> CreateAsync(ShipmentModel model)
    {
        ValidateShipment(model);

        return await ShipmentAcces.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, ShipmentModel model)
    {
        if (id <= 0)
            return false;

        ValidateShipment(model);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.ID);

        if (id != model.ID)
            throw new ArgumentException("The ID must match the model ID.", nameof(id));

        return await ShipmentAcces.Update(id, model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        return await ShipmentAcces.Delete(id);
    }

    // Haalt de order-ID's van een shipment op
    public async Task<PaginationResponse<int>> GetOrdersAsync(int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
            return PaginationResponse<int>.Empty(pagination);

        return await ShipmentAcces.GetOrders(id, pagination);
    }

    // Haalt de items van een shipment op
    public async Task<PaginationResponse<ShipmentItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
            return PaginationResponse<ShipmentItemModel>.Empty(pagination);

        return await Shipment_itemAcces.GetItemsByShipmentId(id, pagination);
    }

    public async Task<bool> UpdateOrdersAsync(int id, IEnumerable<int> orderIds)
    {
        if (id <= 0)
            return false;

        ArgumentNullException.ThrowIfNull(orderIds);

        if (orderIds.Any(orderId => orderId <= 0))
            throw new ArgumentException("Order IDs must be greater than 0.", nameof(orderIds));

            var ids = orderIds.ToList();

        if (ids.Count > 1)
            throw new ArgumentException("Shipment can only have 1 order.", nameof(orderIds));

        foreach (int orderID in ids)
        {
            if (orderID <= 0)
                throw new ArgumentException("Order id must be greater than 0.", nameof(orderIds));

            if (!await OrderAcces.ValidateId(orderID))
                throw new ArgumentException($"Order ID {orderID} does not exist.", nameof(orderIds));
        }

    return await ShipmentAcces.UpdateOrders(id, ids);
    }

    public async Task<bool> UpdateItemsAsync(
        int id,
        IEnumerable<ShipmentItemModel> items)
    {
        if (id <= 0)
            return false;

        ArgumentNullException.ThrowIfNull(items);

        var itemsList = items.ToList();
        foreach (var item in itemsList)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(item.Item_ID);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(item.Amount);
        }

        // behoudt de laatste hoeveelheid voor elk item-ID, zodat duplicaten worden genegeerd
        var newAmounts = itemsList
            .GroupBy(item => item.Item_ID)
            .ToDictionary(group => group.Key, group => group.Last().Amount);

        if (!await ItemAcces.AllExist(newAmounts.Keys))
            throw new ArgumentException("One or more item IDs do not exist.", nameof(items));

        if (await ShipmentAcces.GetById(id) is null)
            return false;

        var currentItems = await Shipment_itemAcces.GetItemsByShipmentId(id);
        var currentAmounts = currentItems.Items
            .GroupBy(item => item.Item_ID)
            .ToDictionary(group => group.Key, group => group.Sum(item => (long)item.Amount));
        var deltas = currentAmounts.Keys
            .Union(newAmounts.Keys)
            .Select(itemId => new
            {
                ItemId = itemId,
                Delta = newAmounts.GetValueOrDefault(itemId)
                    - currentAmounts.GetValueOrDefault(itemId)
            })
            .Where(item => item.Delta != 0)
            .ToDictionary(item => item.ItemId, item => item.Delta);

        var inventories = await InventoryAcces.GetByItemIds(deltas.Keys);
        var inventoriesToUpdate = inventories
            .GroupBy(inventory => inventory.Item_ID)
            .Select(group => group.OrderByDescending(
                inventory => inventory.Quantity_On_Hand).First())
            .Where(inventory => deltas.ContainsKey(inventory.Item_ID))
            .ToList();

        foreach (var inventory in inventoriesToUpdate)
        {
            var quantityOrdered = Math.Max(
                0L,
                inventory.Quantity_Ordered + deltas[inventory.Item_ID]);

            if (quantityOrdered > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(items),
                    "The resulting ordered quantity exceeds the supported range.");

            inventory.Quantity_Ordered = (int)quantityOrdered;
        }

        if (!await InventoryAcces.UpdateOrderedQuantities(inventoriesToUpdate))
            throw new InvalidOperationException("One or more inventory rows could not be updated.");

        await Shipment_itemAcces.ReplaceItemsForShipment(
            id,
            newAmounts.Select(item => new ShipmentItemModel(
                0, id, item.Key, item.Value)));

        return true;
    }
}
