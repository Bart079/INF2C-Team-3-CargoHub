using Microsoft.AspNetCore.Mvc;
using Project.Middleware;

[ApiController]
[Route("api/v2/api-keys")]
[RequirePermission("api_keys")]
[RequireAccountRole("admin")]
public class ApiKeysController : ControllerBase
{
    private readonly IApiKeyManagementService _apiKeyManagementService;

    public ApiKeysController(IApiKeyManagementService apiKeyManagementService)
    {
        _apiKeyManagementService = apiKeyManagementService;
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateApiKeyRequestModel? request)
    {
        var created = await _apiKeyManagementService.CreateAsync(
            request);

        return CreatedAtAction(nameof(Create), created);
    }

    [HttpPost("{id:int}/permissions")]
    public async Task<IActionResult> AddPermission(
        int id,
        [FromBody] AddApiKeyPermissionRequestModel? request)
    {
        var permission = await _apiKeyManagementService.AddPermissionAsync(
            id,
            request);

        return Ok(permission);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _apiKeyManagementService.DeleteAsync(id);
        if (!deleted)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = $"API key with ID {id} was not found or has already been revoked."
            });
        }

        return Ok();
    }
}
