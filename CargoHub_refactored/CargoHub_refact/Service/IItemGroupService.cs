public interface IItemGroupService
{
    Task<PaginationResponse<ItemGroupModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<ItemGroupModel?> GetByIdAsync(int id);
    Task<ItemGroupModel> CreateAsync(ItemGroupModel model);
    Task<bool> UpdateAsync(int id, ItemGroupModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<ItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null);
}
