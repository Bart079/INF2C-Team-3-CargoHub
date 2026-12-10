public interface IApiKeyProfileService
{
    Task<IReadOnlyList<ApiKeyProfileModel>> GetAllAsync();

    Task<ApiKeyProfileModel?> CreateAsync(
        CreateApiKeyProfileRequestModel? request);

    Task<ApiKeyProfileModel?> AddPermissionAsync(
        string? appName,
        AddApiKeyProfilePermissionRequestModel? request);

    Task<bool> RemovePermissionAsync(
        string? appName,
        string? resource,
        string? action);
}
