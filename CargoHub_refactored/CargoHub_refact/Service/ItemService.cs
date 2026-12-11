using Project.DataAccess;
using Project.Common;

public class ItemService : IItemService
{
    private static readonly HashSet<string> AllowedPackagingTypes = new(StringComparer.OrdinalIgnoreCase)
        { "Case", "Carton", "Pallet", "None" };

    private void ValidateItem(ItemModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        ArgumentException.ThrowIfNullOrWhiteSpace(model.Code);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Description);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Model_Number);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Commodity_Code);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Barcode);
        ArgumentOutOfRangeException.ThrowIfNegative(model.Unit_Weight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Item_Line_ID);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Item_Group_ID);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Item_Type_ID);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Min_Purchase_Quantity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Case_Size);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Packaging_Type);
        if (!AllowedPackagingTypes.TryGetValue(model.Packaging_Type, out var packagingType))
            throw new ArgumentException("Invalid packaging type.", nameof(model.Packaging_Type));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Order_Multiple);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Supplier_ID);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Supplier_SKU);

        if (Item_lineAcces.ValidateById(model.Item_Line_ID))
            throw new ArgumentException("Item line ID is not valid / existing.", nameof(model.Item_Line_ID));

        if (Item_groupAcces.ValidateById(model.Item_Group_ID))
            throw new ArgumentException("Item group ID is not valid / existing.", nameof(model.Item_Group_ID));

        if (Item_typeAcces.ValidateById(model.Item_Type_ID))
            throw new ArgumentException("Item type ID is not valid / existing.", nameof(model.Item_Type_ID));

        if (SupplierAcces.ValidateById(model.Supplier_ID))
            throw new ArgumentException("Supplier ID is not valid / existing.", nameof(model.Supplier_ID));

        model.Packaging_Type = packagingType;
    }

    public async Task<PaginationResponse<ItemModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await ItemAcces.GetAll(pagination);
    }

    public async Task<ItemModel?> GetByIdAsync(long id)
    {
        if (id <= 0)
            return null;

        return await ItemAcces.GetById(id);
    }

    public async Task<ItemModel> CreateAsync(ItemModel model)
    {
        ValidateItem(model);

        return await ItemAcces.Create(model);
    }

    public async Task<bool> UpdateAsync(long id, ItemModel model)
    {
        if (id <= 0)
        return false;

        ValidateItem(model);
        ValidationHelper.ValidateUpdateId(id, model.ID);

        return await ItemAcces.Update(id,model);
    }

    public async Task<bool> DeleteAsync(long id)
    {
        if (id <= 0)
        return false;
        
        return await ItemAcces.Delete(id);
    }

    public async Task<PaginationResponse<InventoryModel>> GetInventoryAsync(long id, PaginationQuery? pagination = null)
    {
        if (id <= 0) //misschien bij ongeldige id null
        return PaginationResponse<InventoryModel>.Empty(pagination); //geeft een lege lijst
        
        return await InventoryAcces.GetByItemId(id, pagination);
    }
    public async Task<InventoryTotalsModel?> GetInventoryTotalsAsync(long id)
    {
        if (id <= 0)
        return null;

        return await InventoryAcces.GetInventoryTotals(id);
    }
}
