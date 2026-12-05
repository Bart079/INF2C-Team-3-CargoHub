using Microsoft.AspNetCore.Mvc;
using Project.Middleware;

[ApiController]
[Route("api/v2/access/audits")]
[RequirePermission("access_audits")]
public sealed class AccessAuditsController : ControllerBase
{
    private readonly IAccessLogService _accessLogService;

    public AccessAuditsController(IAccessLogService accessLogService)
    {
        _accessLogService = accessLogService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAuditSummary(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to)
    {
        if (from is null || to is null || from > to)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid period",
                Detail = "Both 'from' and 'to' are required, and 'from' must not be later than 'to'.",
                Status = StatusCodes.Status400BadRequest
            });
        }

        var entries = await _accessLogService.GetAuditEntriesAsync(
            from.Value,
            to.Value);

        return Ok(entries);
    }
}
