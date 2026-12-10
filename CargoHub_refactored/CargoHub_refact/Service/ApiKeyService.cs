using Project.DataAccess;

public class ApiKeyService : IApiKeyService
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

        var account = await AccountAcces.GetById(accountId.Value);

        return new ApiKeyIdentityModel(
            userId.Value,
            accountId,
            account?.Role);
    }

    public async Task<bool> HasPermissionAsync(
        int userId,
        string resource,
        string action)
    {
        if (await UserEndpointPermissionAcces.HasPermission(
                userId,
                resource,
                action))
            return true;

        return await ApiKeyProfileAcces.HasPermission(
            userId,
            resource,
            action);
    }
}
