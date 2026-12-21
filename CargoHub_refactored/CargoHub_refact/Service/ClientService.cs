using Project.DataAccess;
using Project.Common;

public class ClientService(ClientAcces clients) : IClientService
{
    private static void ValidateClient(ClientModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        ArgumentException.ThrowIfNullOrWhiteSpace(model.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Address);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.City);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Zip_Code);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Country);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Province);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Contact_Name);
        ValidationHelper.ValidateEmail(model.Contact_Email, nameof(model.Contact_Email));
        ValidationHelper.ValidatePhoneNumber(model.Contact_Phone, nameof(model.Contact_Phone));
    }

    public async Task<PaginationResponse<ClientModel>> GetAllAsync(PaginationQuery? pagination = null)
    {
        return await clients.GetAll(pagination);
    }

    public async Task<ClientModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
            return null;

        return await clients.GetById(id);
    }

    public async Task<ClientModel> CreateAsync(ClientModel model)
    {
        ValidateClient(model);

        return await clients.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, ClientModel model)
    {
        if (id <= 0)
            return false;

        ValidateClient(model);
        ValidationHelper.ValidateUpdateId(id, model.ID);

        return await clients.Update(id, model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        return await clients.Delete(id);
    }

    public async Task<PaginationResponse<OrderModel>> GetOrdersAsync(int id, PaginationQuery? pagination = null)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id));

        var client = await clients.GetById(id);

        if (client == null)
            throw new KeyNotFoundException("Client not found.");

        return await OrderAcces.GetByClientId(id, pagination);
    }
}
