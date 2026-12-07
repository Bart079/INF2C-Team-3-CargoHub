using Project.DataAccess;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
public class ClientService : IClientService
{
private void ValidateClient(ClientModel model)
{
        ArgumentNullException.ThrowIfNull(model);

        ArgumentException.ThrowIfNullOrWhiteSpace(model.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Address);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.City);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Zip_Code);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Country);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Province);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Contact_Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Contact_Email);

        if (!new EmailAddressAttribute().IsValid(model.Contact_Email))
            throw new ArgumentException("Email address is invalid");

        ArgumentException.ThrowIfNullOrWhiteSpace(model.Contact_Phone);

        if (!Regex.IsMatch(model.Contact_Phone, @"^\+?[0-9 ()]+$"))
            throw new ArgumentException("Phone number is invalid.");

        var digits = Regex.Replace(model.Contact_Phone, @"\D", "");
        if (digits.Length < 8)
            throw new ArgumentException("Phone number is too short.");
}

    public async Task<PaginationResponse<ClientModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await ClientAcces.GetAll(pagination);
    }

    public async Task<ClientModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
        return null;

        return await ClientAcces.GetById(id);
    }

    public async Task<ClientModel> CreateAsync(ClientModel model)
    {
        ValidateClient(model);

        return await ClientAcces.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, ClientModel model)
    {
        if (id <= 0)
        return false;

        ValidateClient(model);

        return await ClientAcces.Update(id,model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        return await ClientAcces.Delete(id);
    }

    public async Task<PaginationResponse<OrderModel>> GetOrdersAsync(int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id));

        var client = await ClientAcces.GetById(id);

        if (client == null)
            throw new KeyNotFoundException("Client not found.");

        return await OrderAcces.GetByClientId(id, pagination);
    }
}
