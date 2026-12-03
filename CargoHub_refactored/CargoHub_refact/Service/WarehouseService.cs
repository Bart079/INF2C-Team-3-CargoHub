using Project.DataAccess;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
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
            ArgumentException.ThrowIfNullOrWhiteSpace(model.Contact_Email);

            if (!new EmailAddressAttribute().IsValid(model.Contact_Email))
                throw new ArgumentException("Email address is invalid");

            ArgumentException.ThrowIfNullOrWhiteSpace(model.Contact_Phone);

            // Validate telefoon nummer formaat
            if (!Regex.IsMatch(model.Contact_Phone, @"^\+?[0-9 ]+$"))
                throw new ArgumentException("Phone number is invalid.");

            // Validate telefoon nummer lengte
            var digits = Regex.Replace(model.Contact_Phone, @"\D", "");
            if (digits.Length < 8)
                throw new ArgumentException("Phone number is too short.");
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
