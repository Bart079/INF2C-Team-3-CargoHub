using Project.DataAccess;
using Project.Common;
public class SupplierService(SupplierAcces suppliers) : ISupplierService
{
    private void ValidateSupplier(SupplierModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        ArgumentException.ThrowIfNullOrWhiteSpace(model.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Address);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.City);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Zip_Code);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Country);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Province);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Contact_Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Code);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Reference);
        ValidationHelper.ValidatePhoneNumber(model.Phone_Number, nameof(model.Phone_Number));
    }

    public async Task<PaginationResponse<SupplierModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await suppliers.GetAll(pagination);
    }

    public async Task<SupplierModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
            return null;

        return await suppliers.GetById(id);
    }

    public async Task<SupplierModel> CreateAsync(SupplierModel model)
    {
        ValidateSupplier(model);

        return await suppliers.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, SupplierModel model)
    {
        if (id <= 0)
            return false;

        ValidateSupplier(model);
        ValidationHelper.ValidateUpdateId(id, model.ID);

        return await suppliers.Update(id, model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        return await suppliers.Delete(id);
    }

    public async Task<PaginationResponse<ItemModel>> GetSupplierItemsAsync(
        int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
            return PaginationResponse<ItemModel>.Empty(pagination);

        return await ItemAcces.GetSupplierItemsById(id, pagination);
    }
}