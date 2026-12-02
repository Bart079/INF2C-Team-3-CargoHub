public interface ISupplierService
{
    Task<PaginationResponse<SupplierModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<SupplierModel?> GetByIdAsync(int id);
    Task<SupplierModel> CreateAsync(SupplierModel model);
    Task<bool> UpdateAsync(int id, SupplierModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<ItemModel>> GetSupplierItemsAsync(int id, PaginationQuery? pagination = null);
}
