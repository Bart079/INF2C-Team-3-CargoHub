public interface IItemTypeService
{
    Task<PaginationResponse<ItemTypeModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<ItemTypeModel?> GetByIdAsync(int id);
    Task<ItemTypeModel> CreateAsync(ItemTypeModel model);
    Task<bool> UpdateAsync(int id, ItemTypeModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<ItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null);
}
