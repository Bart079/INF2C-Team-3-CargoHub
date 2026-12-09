using Microsoft.AspNetCore.Routing;
using Project.Middleware;

public sealed class EndpointPermissionRegistry(EndpointDataSource source,
    ILogger<EndpointPermissionRegistry> logger) : IEndpointPermissionRegistry
{
    public IReadOnlyList<EndpointPermission> GetAll()
    {
        var permissions = new HashSet<EndpointPermission>();
        foreach (var endpoint in source.Endpoints)
        {
            var permission = endpoint.Metadata.GetMetadata<RequirePermissionAttribute>();
            if (permission is null) continue;

            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
            if (methods is null || methods.Count == 0)
            {
                logger.LogWarning("Cannot discover permissions for endpoint {Endpoint}: no explicit HTTP methods.", endpoint.DisplayName);
                continue;
            }

            foreach (var method in methods)
            {
                var action = EndpointPermissionAction.FromHttpMethod(method);
                if (action is null)
                {
                    logger.LogWarning("Unsupported permission method {Method} on {Endpoint}.", method, endpoint.DisplayName);
                    continue;
                }
                permissions.Add(new EndpointPermission(permission.Resource, action));
            }
        }
        return permissions.OrderBy(p => p.Resource, StringComparer.Ordinal)
            .ThenBy(p => p.Action, StringComparer.Ordinal).ToArray();
    }
}
