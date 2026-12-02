public interface ITransferService
{
    Task<PaginationResponse<TransferModel>> GetAllAsync(PaginationQuery? pagination = null);
    Task<TransferModel?> GetByIdAsync(int id);
    Task<TransferModel> CreateAsync(TransferModel model);
    Task<bool> UpdateAsync(int id, TransferModel model);
    Task<bool> DeleteAsync(int id);
    Task<PaginationResponse<TransferItemModel>> GetItemsAsync(int id, PaginationQuery? pagination = null);
    Task<bool> CommitAsync(int id);
}
