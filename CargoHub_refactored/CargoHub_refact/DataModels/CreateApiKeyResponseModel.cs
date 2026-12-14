public class CreateApiKeyResponseModel
{
    public int UserId { get; set; }

    public int AccountId { get; set; }

    public string AppName { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public IReadOnlyList<CreateApiKeyPermissionResponseModel> Permissions { get; set; } =
        Array.Empty<CreateApiKeyPermissionResponseModel>();

    public CreateApiKeyResponseModel()
    {
    }

    public CreateApiKeyResponseModel(
        int userId,
        int accountId,
        string appName,
        string apiKey,
        IReadOnlyList<CreateApiKeyPermissionResponseModel> permissions)
    {
        UserId = userId;
        AccountId = accountId;
        AppName = appName;
        ApiKey = apiKey;
        Permissions = permissions;
    }
}

public class CreateApiKeyPermissionResponseModel
{
    public string Resource { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public CreateApiKeyPermissionResponseModel()
    {
    }

    public CreateApiKeyPermissionResponseModel(string resource, string action)
    {
        Resource = resource;
        Action = action;
    }
}
