public interface ILocationService
{
    Task<PaginationResponse<LocationModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<LocationModel?> GetByIdAsync(int id);
    Task<LocationModel> CreateAsync(LocationModel model);
    Task<bool> UpdateAsync(int id, LocationModel model);
    Task<bool> DeleteAsync(int id);
}
