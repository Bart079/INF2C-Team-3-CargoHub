using Microsoft.AspNetCore.Mvc;
using Project.Middleware;

[ApiController]
[Route("api/v2/rate-limits")]
[RequirePermission("rate-limits")]
[RequireAccountRole("admin")]
public class RateLimitsController : ControllerBase
{
    private readonly IRateLimitConfigurationManagementService _service;

    public RateLimitsController(IRateLimitConfigurationManagementService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await _service.GetAllAsync());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var configuration = await _service.GetByIdAsync(id);
        return configuration is null ? NotFound() : Ok(configuration);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] RateLimitConfigurationModel model)
    {
        var created = await _service.CreateAsync(model);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] RateLimitConfigurationModel model)
    {
        return await _service.UpdateAsync(id, model) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        return await _service.DeleteAsync(id) ? NoContent() : NotFound();
    }
}
