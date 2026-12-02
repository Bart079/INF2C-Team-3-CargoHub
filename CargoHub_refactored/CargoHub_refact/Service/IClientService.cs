public interface IClientService
{
    Task<PaginationResponse<ClientModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<ClientModel?> GetByIdAsync(int id);
    Task<ClientModel> CreateAsync(ClientModel model);
    Task<bool> UpdateAsync(int id, ClientModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<OrderModel>> GetOrdersAsync(int id, PaginationQuery? pagination = null);
}
