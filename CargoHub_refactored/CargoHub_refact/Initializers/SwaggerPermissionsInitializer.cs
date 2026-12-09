using Project.DataAccess;

namespace Project.Initializers;

public static class SwaggerPermissionsInitializer
{
    public static async Task RunAsync(WebApplication app)
    {
        // Opt-in en alleen voor een lokale developmentomgeving.
        if (!app.Environment.IsDevelopment() ||
            !app.Configuration.GetValue<bool>("SwaggerPermissions:Enabled"))
            return;

        var userId = app.Configuration.GetValue<int>("SwaggerPermissions:UserId");
        if (userId <= 0)
            throw new InvalidOperationException("Set SwaggerPermissions:UserId to the development Swagger API-key ID.");

        var registry = app.Services.GetRequiredService<IEndpointPermissionRegistry>();
        var permissions = registry.GetAll();
        var added = await UserEndpointPermissionAcces.GrantMissingSwaggerPermissions(userId, permissions);
        app.Logger.LogInformation("Swagger permission synchronization: {Added} permissions added for API-key ID {UserId}.", added, userId);
    }
}
