public class CreateApiKeyRequestModel
{
    public int AccountId { get; set; }

    public string? AppName { get; set; }

    public IReadOnlyList<CreateApiKeyPermissionRequestModel?>? Permissions { get; set; }
}

public class CreateApiKeyPermissionRequestModel
{
    public string? Resource { get; set; }

    public string? Action { get; set; }
}
