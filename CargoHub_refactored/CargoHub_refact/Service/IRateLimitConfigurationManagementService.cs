public interface IRateLimitConfigurationManagementService
{
    Task<IEnumerable<RateLimitConfigurationModel>> GetAllAsync();
    Task<RateLimitConfigurationModel?> GetByIdAsync(int id);
    Task<RateLimitConfigurationModel> CreateAsync(RateLimitConfigurationModel model);
    Task<bool> UpdateAsync(int id, RateLimitConfigurationModel model);
    Task<bool> DeleteAsync(int id);
    Task<RateLimitOptions> GetEffectiveOptionsAsync(int userId, string method, string route);
}
