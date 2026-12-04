public interface IItemLineService
{
    Task<PaginationResponse<ItemLineModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<ItemLineModel?> GetByIdAsync(int id);
    Task<ItemLineModel> CreateAsync(ItemLineModel model);
    Task<bool> UpdateAsync(int id, ItemLineModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<ItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null);
}
