namespace Project.Middleware;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class RequireAccountRoleAttribute : Attribute
{
    public string Role { get; }

    public RequireAccountRoleAttribute(string role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        Role = role;
    }
}
