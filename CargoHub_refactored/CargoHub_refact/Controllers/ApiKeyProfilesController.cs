using Microsoft.AspNetCore.Mvc;
using Project.Middleware;

[ApiController]
[Route("api/v2/api-key-profiles")]
[RequirePermission("api_keys")]
[RequireAccountRole("admin")]
public class ApiKeyProfilesController : ControllerBase
{
    private readonly IApiKeyProfileService _apiKeyProfileService;

    public ApiKeyProfilesController(IApiKeyProfileService apiKeyProfileService)
    {
        _apiKeyProfileService = apiKeyProfileService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _apiKeyProfileService.GetAllAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateApiKeyProfileRequestModel? request)
    {
        var created = await _apiKeyProfileService.CreateAsync(request);
        if (created is null)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = $"API-key profile '{request?.AppName}' already exists."
            });
        }

        return CreatedAtAction(nameof(GetAll), created);
    }

    [HttpPost("{appName}/permissions")]
    public async Task<IActionResult> AddPermission(
        string appName,
        [FromBody] AddApiKeyProfilePermissionRequestModel? request)
    {
        var profile = await _apiKeyProfileService.AddPermissionAsync(
            appName,
            request);
        if (profile is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = $"API-key profile '{appName}' was not found."
            });
        }

        return Ok(profile);
    }

    [HttpDelete("{appName}/permissions/{resource}/{permissionAction}")]
    public async Task<IActionResult> RemovePermission(
        string appName,
        string resource,
        string permissionAction)
    {
        var removed = await _apiKeyProfileService.RemovePermissionAsync(
            appName,
            resource,
            permissionAction);
        if (!removed)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = $"Permission '{resource}:{permissionAction}' was not found in profile '{appName}'. The profile may also not exist."
            });
        }

        return NoContent();
    }
}
