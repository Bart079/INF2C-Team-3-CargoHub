using Microsoft.AspNetCore.Mvc;
using Project.Middleware;

[ApiController]
[Route("api/v2/orders")]
[RequirePermission("orders")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] PaginationQuery pagination)
    {
        var result = await _orderService.GetAllAsync(pagination);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var result = await _orderService.GetByIdAsync(id);
        if (result == null)
            return NotFound();

        return Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] OrderModel model)
    {
        var created = await _orderService.CreateAsync(model);
        return CreatedAtAction(nameof(GetById), new { id = created.ID }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] OrderModel model)
    {
        var updated = await _orderService.UpdateAsync(id, model);
        if (!updated)
            return NotFound();

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _orderService.DeleteAsync(id);
        if (!deleted)
            return NotFound();

        return NoContent();
    }

    [HttpGet("{id:int}/items")]
    public async Task<IActionResult> GetItems(int id, [FromQuery] PaginationQuery pagination)
    {
        var parent = await _orderService.GetByIdAsync(id);
        if (parent == null)
            return NotFound();

        var result = await _orderService.GetItemsAsync(id, pagination);
        return Ok(result);
    }

    [HttpPut("{id:int}/items")]
    public async Task<IActionResult> UpdateItems(int id, [FromBody] IEnumerable<OrderItemModel> items)
    {
        var updated = await _orderService.UpdateItemsAsync(id, items);
        if (!updated)
            return NotFound();

        return NoContent();
    }
}