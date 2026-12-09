public sealed record EndpointPermission(string Resource, string Action);

public interface IEndpointPermissionRegistry
{
    IReadOnlyList<EndpointPermission> GetAll();
}
