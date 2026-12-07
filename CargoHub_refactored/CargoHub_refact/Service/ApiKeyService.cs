using Project.DataAccess;

public sealed class ApiKeyService : IApiKeyService
{
    public async Task<ApiKeyIdentity?> GetIdentityAsync(string apiKey)
    {
        int? userId = await UserAcces.GetUserId(apiKey);
        if (userId is null)
        {
            return null;
        }

        int? accountId = await UserAcces.GetAccountId(apiKey);
        if (accountId is null)
        {
            return new ApiKeyIdentity(userId.Value, null, null);
        }

        var account = await AccountAcces.GetById(accountId.Value);

        return new ApiKeyIdentity(
            userId.Value,
            accountId,
            account?.Role);
    }

    public Task<bool> HasPermissionAsync(
        int userId,
        string resource,
        string action) =>
        UserEndpointPermissionAcces.HasPermission(
            userId,
            resource,
            action);
}
