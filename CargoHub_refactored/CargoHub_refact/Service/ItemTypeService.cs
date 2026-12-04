using Project.DataAccess;

public class ItemTypeService : IItemTypeService
{
    private void ValidateItemType(ItemTypeModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Description);

        // Controleer of de naam een bestaande ItemType is
        if (Item_typeAcces.ValidatedByName(model.Name))
            throw new ArgumentException("Invalid type name.", nameof(model.Name));
    }
    public async Task<PaginationResponse<ItemTypeModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await Item_typeAcces.GetAll(pagination);
    }

    public async Task<ItemTypeModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
        return null;

        return await Item_typeAcces.GetById(id);
    }

    public async Task<ItemTypeModel> CreateAsync(ItemTypeModel model)
    {
        ValidateItemType(model);

        return await Item_typeAcces.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, ItemTypeModel model)
    {
        if (id <= 0)
        return false;

        ValidateItemType(model);

        return await Item_typeAcces.Update(id,model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
        return false; 

        return await Item_typeAcces.Delete(id);
    }

    public async Task<PaginationResponse<ItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
        return PaginationResponse<ItemModel>.Empty(pagination); //geeft een lege lijst

        return await Item_typeAcces.GetItems(id, pagination);
    }
}
