
using Project.DataAccess;

public class ApiKeyManagementService : IApiKeyManagementService
{
    public async Task<CreateApiKeyResponseModel> CreateAsync(
        CreateApiKeyRequestModel? request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.AccountId <= 0)
            throw new ArgumentException(
                "A valid account ID is required.", nameof(request));

        await GetManageableAccountAsync(request.AccountId);

        var appName = request.AppName?.Trim();
        if (string.IsNullOrWhiteSpace(appName))
            throw new ArgumentException(
                "An app name is required.", nameof(request));

        if (appName.Length > 100)
            throw new ArgumentException(
                "App name cannot exceed 100 characters.", nameof(request));

        var profile = await ApiKeyProfileAcces.GetByName(appName);
        if (profile is null)
            throw new KeyNotFoundException(
                $"API-key profile '{appName}' was not found.");
        if (profile.Permissions.Count == 0)
            throw new ArgumentException(
                "The selected app name has no endpoint permissions.",
                nameof(request));
        var apiKey = await UserAcces.Create(
            profile.AppName, request.AccountId);
        var userId = await UserAcces.GetUserId(apiKey)
            ?? throw new InvalidOperationException(
                "The newly created API key could not be retrieved.");

        return new CreateApiKeyResponseModel(
            userId,
            request.AccountId,
            profile.AppName,
            apiKey,
            profile.Permissions);
    }

    public async Task<CreateApiKeyPermissionResponseModel> AddPermissionAsync(
        int id,
        AddApiKeyPermissionRequestModel? request)
    {
        ArgumentNullException.ThrowIfNull(request);
        int accountId = await UserAcces.GetAccountIdbyUserId(id)
            ?? throw new InvalidOperationException(
                "Account ID could not be retrieved.");
        await GetManageableAccountAsync(accountId);
        var (resource, action) = ApiKeyPermissionValidator.Normalize(
            request.Resource,
            request.Action);
        if (!await UserAcces.IsActive(id))
            throw new KeyNotFoundException(
                $"Active API key with ID {id} was not found.");
        await UserEndpointPermissionAcces.GrantIfMissing(
            id,
            resource,
            action);
        return new CreateApiKeyPermissionResponseModel(
            resource, action);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        int accountId = await UserAcces.GetAccountIdbyUserId(id)
            ?? throw new InvalidOperationException(
                "Account ID could not be retrieved.");
        await GetManageableAccountAsync(accountId);
        return await UserAcces.SoftDelete(id);
    }

    private static async Task<AccountModel> GetManageableAccountAsync(
        int accountId)
    {
        var account = await AccountAcces.GetById(accountId)
            ?? throw new KeyNotFoundException(
                $"Account with ID {accountId} was not found.");

        if (account.Role == "root")
        {
            throw new UnauthorizedAccessException(
                "An admin cannot manage API keys for a root account.");
        }

        return account;
    }
}
