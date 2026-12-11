using Project.DataAccess;
//misschien 2 parameters nodig om te zoeken location id en item id
public class InventoryService : IInventoryService
{
    private void ValidateInventory(InventoryModel model)
{
    ArgumentNullException.ThrowIfNull(model);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Item_ID);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Location_ID);
    ArgumentOutOfRangeException.ThrowIfNegative(model.Quantity_On_Hand);
    ArgumentOutOfRangeException.ThrowIfNegative(model.Quantity_Expected);
    ArgumentOutOfRangeException.ThrowIfNegative(model.Quantity_Ordered);
    ArgumentOutOfRangeException.ThrowIfNegative(model.Quantity_Allocated);

    if (ItemAcces.ValidatedById(model.Item_ID))
        throw new ArgumentException("Item ID is not valid / existing.", nameof(model.Item_ID));

    if (LocationAcces.ValidatedById(model.Location_ID))
        throw new ArgumentException("Location ID is not valid / existing.", nameof(model.Location_ID));
}
    public async Task<PaginationResponse<InventoryModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await InventoryAcces.GetAll(pagination);
    }

    public async Task<InventoryModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
        return null;

        return await InventoryAcces.GetById(id);
    }

    public async Task<InventoryModel> CreateAsync(InventoryModel model)
    {
        ValidateInventory(model);

        return await InventoryAcces.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, InventoryModel model)
    {
        if (id <= 0)
        return false;

        ValidateInventory(model);

        if (id != model.ID)
            throw new ArgumentException("The ID must match the model ID.", nameof(id));

        return await InventoryAcces.Update(id,model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
        return false;

        return await InventoryAcces.Delete(id);
    }
}
