using Project.DataAccess;
using Project.Common;
public class WarehouseService(WarehouseAcces warehouses) : IWarehouseService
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
        return await warehouses.GetAll(pagination);
    }

    public async Task<WarehouseModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
        return null;

        return await warehouses.GetById(id);
    }

    public async Task<WarehouseModel> CreateAsync(WarehouseModel model)
    {
        ValidateWarehouse(model);

        return await warehouses.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, WarehouseModel model)
    {
        if (id <= 0)
        return false;

        ValidateWarehouse(model);
        ValidationHelper.ValidateUpdateId(id, model.ID);

        return await warehouses.Update(id,model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        return await warehouses.Delete(id);
    }


    public async Task<PaginationResponse<LocationModel>> GetLocationsAsync(
        int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id));

        var warehouse = await warehouses.GetById(id);

        if (warehouse == null)
            throw new KeyNotFoundException("Location not found.");

        return await LocationAcces.GetWarehousesLocations(id, pagination);
    }
}
