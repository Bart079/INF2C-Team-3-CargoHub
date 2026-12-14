using Project.DataAccess;
using Project.Common;

public class LocationService : ILocationService
{
    private void ValidateLocation(LocationModel model)
    {
            ArgumentNullException.ThrowIfNull(model);
            ArgumentOutOfRangeException.ThrowIfNegative(model.ID);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(model.Warehouse_ID);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Code);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Name, nameof(model.Name));
    }
    public async Task<PaginationResponse<LocationModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await LocationAcces.GetAll(pagination);
    }

    public async Task<LocationModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
        return null;

        return await LocationAcces.GetById(id);
    }

    public async Task<LocationModel> CreateAsync(LocationModel model)
    {
        ValidateLocation(model);

        return await LocationAcces.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, LocationModel model)
    {
        if (id <= 0)
        return false;

        ValidateLocation(model);
        ValidationHelper.ValidateUpdateId(id, model.ID);

        return await LocationAcces.Update(id,model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        return await LocationAcces.Delete(id);
    }
}
