public interface IOrderService
{
    Task<PaginationResponse<OrderModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<OrderModel?> GetByIdAsync(int id);
    Task<OrderModel> CreateAsync(OrderModel model);
    Task<bool> UpdateAsync(int id, OrderModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<OrderItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null);
    Task<bool> UpdateItemsAsync(int id, IEnumerable<OrderItemModel> items);
}
