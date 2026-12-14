public class ApiKeyProfileModel
{
    public string AppName { get; set; } = string.Empty;

    public IReadOnlyList<CreateApiKeyPermissionResponseModel> Permissions { get; set; } =
        Array.Empty<CreateApiKeyPermissionResponseModel>();
}
