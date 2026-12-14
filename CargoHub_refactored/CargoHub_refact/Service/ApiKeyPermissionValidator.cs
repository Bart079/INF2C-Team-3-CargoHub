internal static class ApiKeyPermissionValidator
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
            "warehouses",
            "rate-limits"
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

    public static (string Resource, string Action) Normalize(
        string? resourceName,
        string? actionName)
    {
        var resource = resourceName?.Trim();
        if (string.IsNullOrWhiteSpace(resource))
            throw new ArgumentException("A resource is required.", nameof(resourceName));

        var action = actionName?.Trim();
        if (string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("An action is required.", nameof(actionName));

        resource = resource.ToLowerInvariant();
        action = action.ToLowerInvariant();
        if (!AllowedResources.Contains(resource))
            throw new ArgumentException(
                $"Resource '{resourceName}' is not supported. Supported resources are: {string.Join(", ", AllowedResources.OrderBy(value => value, StringComparer.Ordinal))}.",
                nameof(resourceName));
        if (!AllowedActions.Contains(action))
            throw new ArgumentException(
                $"Action '{actionName}' is not supported. Supported actions are: {string.Join(", ", AllowedActions.OrderBy(value => value, StringComparer.Ordinal))}.",
                nameof(actionName));

        return (resource, action);
    }
}
