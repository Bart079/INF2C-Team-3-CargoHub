public interface IShipmentService
{
    Task<PaginationResponse<ShipmentModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<ShipmentModel?> GetByIdAsync(int id);
    Task<ShipmentModel> CreateAsync(ShipmentModel model);
    Task<bool> UpdateAsync(int id, ShipmentModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<int>> GetOrdersAsync(int id, PaginationQuery? pagination = null);
    Task<PaginationResponse<ShipmentItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null);
    Task<bool> UpdateOrdersAsync(int id, IEnumerable<int> orderIds);
    Task<bool> UpdateItemsAsync(int id, IEnumerable<ShipmentItemModel> items);
}
