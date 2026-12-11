using Project.DataAccess;
using Project.Common;
public class WarehouseService : IWarehouseService
{
    private void ValidateWarehouse(WarehouseModel model)
    {
            ArgumentNullException.ThrowIfNull(model);

            ArgumentException.ThrowIfNullOrWhiteSpace(model.Code);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Name);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Address);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.City);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Zip_Code);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Province);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Country);
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Contact_Name);
            ValidationHelper.ValidateEmail(model.Contact_Email, nameof(model.Contact_Email));
            ValidationHelper.ValidatePhoneNumber(model.Contact_Phone, nameof(model.Contact_Phone));
        }
    public async Task<PaginationResponse<WarehouseModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await WarehouseAcces.GetAll(pagination);
    }

    public async Task<WarehouseModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
        return null;

        return await WarehouseAcces.GetById(id);
    }

    public async Task<WarehouseModel> CreateAsync(WarehouseModel model)
    {
        ValidateWarehouse(model);

        return await WarehouseAcces.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, WarehouseModel model)
    {
        if (id <= 0)
        return false;

        ValidateWarehouse(model);
        ValidationHelper.ValidateUpdateId(id, model.ID);

        if (id != model.ID)
        throw new ArgumentException("The ID must match the model ID.", nameof(id));

        return await WarehouseAcces.Update(id,model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        return await WarehouseAcces.Delete(id);
    }

//checkt niet of ID ongeldig is of dat er geen orders zijn
    public async Task<PaginationResponse<LocationModel>> GetLocationsAsync(
        int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
        return PaginationResponse<LocationModel>.Empty(pagination); //geeft een lege lijst

        return await LocationAcces.GetWarehousesLocations(id, pagination);
    }
}
