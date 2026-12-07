public sealed record ApiKeyIdentity(
    int UserId,
    int? AccountId,
    string? Role);
