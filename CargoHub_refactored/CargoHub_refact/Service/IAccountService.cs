public interface IAccountService
{
    Task<IEnumerable<AccountModel>> GetAllAsync();
    Task<AccountModel?> GetByIdAsync(int id);
    Task<AccountModel> CreateAsync(AccountModel model);
    Task<bool> UpdateAsync(int id, AccountModel model);
    Task<bool> DeleteAsync(int id);
}