using Project.DataAccess;

public class ApiKeyProfileService : IApiKeyProfileService
{
    public Task<IReadOnlyList<ApiKeyProfileModel>> GetAllAsync() =>
        ApiKeyProfileAcces.GetAll();

    public async Task<ApiKeyProfileModel?> CreateAsync(
        CreateApiKeyProfileRequestModel? request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var appName = NormalizeAppName(request.AppName);
        var (resource, action) = ApiKeyPermissionValidator.Normalize(
            request.Resource,
            request.Action);

        if (!await ApiKeyProfileAcces.Create(appName, resource, action))
            return null;

        return await ApiKeyProfileAcces.GetByName(appName)
            ?? throw new InvalidOperationException(
                "The newly created API-key profile could not be retrieved.");
    }

    public async Task<ApiKeyProfileModel?> AddPermissionAsync(
        string? appName,
        AddApiKeyProfilePermissionRequestModel? request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var normalizedAppName = NormalizeAppName(appName);
        var (resource, action) = ApiKeyPermissionValidator.Normalize(
            request.Resource,
            request.Action);

        return await ApiKeyProfileAcces.AddPermission(
            normalizedAppName,
            resource,
            action);
    }

    public Task<bool> RemovePermissionAsync(
        string? appName,
        string? resource,
        string? action)
    {
        var normalizedAppName = NormalizeAppName(appName);
        var (normalizedResource, normalizedAction) =
            ApiKeyPermissionValidator.Normalize(resource, action);

        return ApiKeyProfileAcces.RemovePermission(
            normalizedAppName,
            normalizedResource,
            normalizedAction);
    }

    private static string NormalizeAppName(string? appName)
    {
        var normalizedAppName = appName?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedAppName))
            throw new ArgumentException("An app name is required.", nameof(appName));
        if (normalizedAppName.Length > 100)
            throw new ArgumentException("App name cannot exceed 100 characters.", nameof(appName));

        return normalizedAppName;
    }

}
