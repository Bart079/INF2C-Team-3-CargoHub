using Project.DataAccess;

public class ApiKeyService(AccountAcces accounts) : IApiKeyService
{
    public async Task<ApiKeyIdentityModel?> GetIdentityAsync(string apiKey)
    {
        int? userId = await UserAcces.GetUserId(apiKey);
        if (userId is null)
        {
            return null;
        }

        int? accountId = await UserAcces.GetAccountId(apiKey);
        if (accountId is null)
        {
            return new ApiKeyIdentityModel(userId.Value, null, null);
        }

        var role = await accounts.GetRoleById(accountId.Value);

        return new ApiKeyIdentityModel(
            userId.Value,
            accountId,
            role);
    }

    public async Task<bool> HasPermissionAsync(
        int userId,
        string resource,
        string action)
        => await ApiKeyProfileAcces.HasEffectivePermission(
            userId,
            resource,
            action);
}
