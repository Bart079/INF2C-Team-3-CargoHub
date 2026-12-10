using Project.DataAccess;

public class ApiKeyManagementService : IApiKeyManagementService
{
    private static readonly HashSet<string> AllowedResources =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "access_audits",
            "accounts",
            "api_keys",
            "clients",
            "inventories",
            "item_groups",
            "item_lines",
            "item_types",
            "items",
            "locations",
            "metrics",
            "orders",
            "shipments",
            "suppliers",
            "transfers",
            "warehouses"
        };

    private static readonly HashSet<string> AllowedActions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "get",
            "post",
            "put",
            "delete",
            "patch"
        };

    public async Task<CreateApiKeyResponseModel?> CreateAsync(
        CreateApiKeyRequestModel? request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (request.AccountId <= 0)
            throw new ArgumentException("A valid account ID is required.", nameof(request));

        var appName = request.AppName?.Trim();
        if (string.IsNullOrWhiteSpace(appName))
            throw new ArgumentException("An app name is required.", nameof(request));
        if (appName.Length > 100)
            throw new ArgumentException("App name cannot exceed 100 characters.", nameof(request));
        if (request.Permissions is null || request.Permissions.Count == 0)
            throw new ArgumentException("At least one endpoint permission is required.", nameof(request));

        var permissions = request.Permissions
            .Select(permission =>
            {
                ArgumentNullException.ThrowIfNull(permission);

                var resourceName = permission.Resource?.Trim();
                if (string.IsNullOrWhiteSpace(resourceName))
                    throw new ArgumentException("A resource is required.", nameof(request));

                var actionName = permission.Action?.Trim();
                if (string.IsNullOrWhiteSpace(actionName))
                    throw new ArgumentException("An action is required.", nameof(request));

                var resource = resourceName.ToLowerInvariant();
                var action = actionName.ToLowerInvariant();
                if (!AllowedResources.Contains(resource))
                    throw new ArgumentException(
                        $"Resource '{resourceName}' is not supported. Supported resources are: {string.Join(", ", AllowedResources.OrderBy(value => value, StringComparer.Ordinal))}.",
                        nameof(request));
                if (!AllowedActions.Contains(action))
                    throw new ArgumentException(
                        $"Action '{actionName}' is not supported. Supported actions are: {string.Join(", ", AllowedActions.OrderBy(value => value, StringComparer.Ordinal))}.",
                        nameof(request));

                return (Resource: resource, Action: action);
            })
            .Distinct()
            .ToArray();

        if (await AccountAcces.GetById(request.AccountId) is null)
            return null;

        var apiKey = await UserAcces.Create(appName, request.AccountId);
        var userId = await UserAcces.GetUserId(apiKey)
            ?? throw new InvalidOperationException(
                "The newly created API key could not be retrieved.");

        foreach (var permission in permissions)
        {
            await UserEndpointPermissionAcces.Grant(
                userId,
                permission.Resource,
                permission.Action);
        }

        return new CreateApiKeyResponseModel(
            userId,
            request.AccountId,
            appName,
            apiKey,
            permissions
                .Select(permission =>
                    new CreateApiKeyPermissionResponseModel(
                        permission.Resource,
                        permission.Action))
                .ToArray());
    }
}
