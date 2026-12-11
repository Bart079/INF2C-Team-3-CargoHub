using Project.DataAccess;
using Project.Common;

public class ItemTypeService : IItemTypeService
{
    private void ValidateItemType(ItemTypeModel model, int? excludeId = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Description);

        // Bij een update telt het huidige record niet mee als duplicaat.
        if (Item_typeAcces.ValidatedByName(model.Name, excludeId))
            throw new ArgumentException("Item type name already exists.", nameof(model.Name));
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

        ValidateItemType(model, id);
        ValidationHelper.ValidateUpdateId(id, model.ID);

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
