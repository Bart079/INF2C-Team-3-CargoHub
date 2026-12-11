public class ApiKeyIdentityModel
{
    public int UserId { get; set; }

    public int? AccountId { get; set; }

    public string? Role { get; set; }

    public ApiKeyIdentityModel()
    {
    }

    public ApiKeyIdentityModel(int userId, int? accountId, string? role)
    {
        UserId = userId;
        AccountId = accountId;
        Role = role;
    }
}
