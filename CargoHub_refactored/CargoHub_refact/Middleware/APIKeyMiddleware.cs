using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace Project.Middleware;

public class APIKeyMiddleware
{ // delegate verwerkt http request 
    private readonly RequestDelegate _next;

    public APIKeyMiddleware(RequestDelegate next)
    {
        _next = next;
    }
    public async Task InvokeAsync(
        HttpContext context,
        IApiKeyService apiKeyService)
    {

        // Health endpoint mag zonder API-key worden aangeroepen
        if (context.Request.Path.Equals(
            "/api/v2/health",
            StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var apikey = context.Request.Headers["X-API-KEY"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(apikey))
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "API key ontbreekt");

            return;
        }

        var identity = await apiKeyService.GetIdentityAsync(apikey);

        if (identity is null)
        {
            await WriteProblemAsync(
                context,
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "Ongeldige API key");

            return;
        }

        // Bewaar het ID van de gevalideerde API-key voor rate limiting.
        context.Items[ApiRequestIdentity.UserIdKey] = identity.UserId;

        if (identity.AccountId is int authenticatedAccountId)
        {
            context.Items[ApiRequestIdentity.AccountIdKey] =
                authenticatedAccountId;
            if (identity.Role is not null)
            {
                context.Items[ApiRequestIdentity.RoleKey] = identity.Role;
            }
        }

        var endpoint = context.GetEndpoint();
        var requiredPermission =
            endpoint?.Metadata.GetMetadata<RequirePermissionAttribute>();
        var requiredRole = endpoint?.Metadata.GetMetadata<RequireAccountRoleAttribute>();
        var controllerAction = endpoint?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (controllerAction is not null || requiredPermission is not null || requiredRole is not null)
        {
            var action = GetAction(context.Request.Method);

            if (requiredPermission is null || action is null)
            {
                await WriteProblemAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "Forbidden",
                    "Geen toestemming voor dit endpoint");

                return;
            }

            var hasPermission = await apiKeyService.HasPermissionAsync(
                identity.UserId,
                requiredPermission.Resource,
                action);
            if (!hasPermission)
            {
                await WriteProblemAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "Forbidden",
                    "Geen toestemming voor dit endpoint");

                return;
            }
            if (requiredRole is not null &&
                !string.Equals(
                    ApiRequestIdentity.GetRole(context),
                    requiredRole.Role,
                    StringComparison.OrdinalIgnoreCase))
            {
                await WriteProblemAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "Forbidden",
                    "Geen toestemming voor deze accountrol");

                return;
            }
        }

        await _next(context);
    }

    private static async Task WriteProblemAsync(
    HttpContext context,
    int statusCode,
    string title,
    string detail)
    {
        context.Response.StatusCode = statusCode;

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        await context.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json");
    }

    private static string? GetAction(string method)
    {
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method))
            return "get";
        if (HttpMethods.IsPost(method))
            return "post";
        if (HttpMethods.IsPut(method))
            return "put";
        if (HttpMethods.IsDelete(method))
            return "delete";
        if (HttpMethods.IsPatch(method))
            return "patch";

        return null;
    }
}