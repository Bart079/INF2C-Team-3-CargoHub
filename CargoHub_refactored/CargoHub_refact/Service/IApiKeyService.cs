public interface IApiKeyService
{
    Task<ApiKeyIdentityModel?> GetIdentityAsync(string apiKey);

    Task<bool> HasPermissionAsync(
        int userId,
        string resource,
        string action);
}
