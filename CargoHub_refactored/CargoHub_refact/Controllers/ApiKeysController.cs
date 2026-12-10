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
        [FromBody] CreateApiKeyRequestModel? request,
        CancellationToken cancellationToken)
    {
        var created = await _apiKeyManagementService.CreateAsync(
            request,
            cancellationToken);
        if (created is null)
            return NotFound();

        return CreatedAtAction(nameof(Create), created);
    }
}
