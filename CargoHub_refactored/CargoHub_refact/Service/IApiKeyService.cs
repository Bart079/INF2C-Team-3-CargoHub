public interface IApiKeyService
{
    Task<ApiKeyIdentity?> GetIdentityAsync(string apiKey);

    Task<bool> HasPermissionAsync(
        int userId,
        string resource,
        string action);
}
