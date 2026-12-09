namespace Project.Middleware;

public static class ApiRequestIdentity
{
    public const string UserIdKey = "CargoHub.UserId";
    public const string AccountIdKey = "CargoHub.AccountId";
    public const string RoleKey = "CargoHub.Role";

    public static int? GetUserId(HttpContext context) =>
        context.Items.TryGetValue(UserIdKey, out var value) &&
        value is int userId
            ? userId
            : null;

    public static int? GetAccountId(HttpContext context) =>
        context.Items.TryGetValue(AccountIdKey, out var value) &&
        value is int accountId
            ? accountId
            : null;

    public static string? GetRole(HttpContext context) =>
        context.Items.TryGetValue(RoleKey, out var value)
            ? value as string
            : null;
}
