public interface IWarehouseService
{
    Task<PaginationResponse<WarehouseModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<WarehouseModel?> GetByIdAsync(int id);
    Task<WarehouseModel> CreateAsync(WarehouseModel model);
    Task<bool> UpdateAsync(int id, WarehouseModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<LocationModel>> GetLocationsAsync(int id, PaginationQuery? pagination = null);
}
