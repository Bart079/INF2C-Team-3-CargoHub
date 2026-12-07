using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Project.Middleware;

[ApiController]
[Route("api/v2/metrics/performance")]
[RequirePermission("metrics")]
[RequireAccountRole("admin")]
public class PerformanceMetricsController : ControllerBase
{
    private readonly IPerformanceMetricsService _metricsService;

    public PerformanceMetricsController(IPerformanceMetricsService metricsService)
    {
        _metricsService = metricsService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PerformanceMetricsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(
        [FromQuery] string? from, [FromQuery] string? to,
        CancellationToken cancellationToken)
    {
        bool validFrom = DateOnly.TryParseExact(from, "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var fromDate);
        bool validTo = DateOnly.TryParseExact(to, "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var toDate);

        if (!validFrom)
            ModelState.AddModelError("from", "From is required in yyyy-MM-dd format.");
        if (!validTo)
            ModelState.AddModelError("to", "To is required in yyyy-MM-dd format.");
        if (validFrom && validTo && fromDate > toDate)
            ModelState.AddModelError("to", "To must be on or after from.");

        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var metrics = await _metricsService.GetAsync(fromDate, toDate, cancellationToken);
        return Ok(metrics);
    }
}
