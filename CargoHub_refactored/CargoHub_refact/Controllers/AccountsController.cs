using Microsoft.AspNetCore.Mvc;
using Project.Middleware;
using Project.DataAccess;

[ApiController]
[Route("api/v2/Accounts")]
[RequirePermission("accounts")]
public class AccountsController : ControllerBase
{
    // Service die de controller gebruikt
    private readonly IAccountService _accountService;

    // Constructor: service wordt meegegeven
    public AccountsController(IAccountService accountService)
    {
        _accountService = accountService;
    }

    [HttpGet("test")]
    public IActionResult Test()
    {
        return Ok("AccountsController work!!!");
    }

    // GET: api/v2/accounts
    // Alle accounts ophalen
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var accounts = await _accountService.GetAllAsync();
        return Ok(accounts);
    }

    // GET: api/v2/accounts/1
    // Een account ophalen op basis van ID
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var account = await _accountService.GetByIdAsync(id);

        if (account == null)
            return NotFound();

        return Ok(account);
    }

    // POST: api/v2/accounts
    // Nieuwe account toevoegen
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AccountModel account)
    {
        var createdAccount =
            await _accountService.CreateAsync(account);

        return CreatedAtAction(
            nameof(GetById),
            new { id = createdAccount.AccountId },
            createdAccount
        );
    }

    // PUT: api/v2/accounts/1
    // Bestaande account aanpassen
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] AccountModel account)
    {
        var updated = await _accountService.UpdateAsync(id, account);

        if (!updated)
            return NotFound();

        return Ok();
    }

    // PUT: api/v2/Accounts/5/notification-receiver
    [HttpPut("{id:int}/notification-receiver")]
    public async Task<IActionResult> SetNotificationReceiver(int id)
    {
        if (id <= 0)
            return BadRequest("Invalid account ID.");

        var updated = await NotificationSettingsAcces.SetSelectedManager(id);

        if (!updated)
            return BadRequest("The selected account does not exist or is not a manager.");

        return Ok(new
        {
            message = "Notification receiver updated.",
            managerId = id
        });
    }

    [HttpGet("notification-receiver")]
    public async Task<IActionResult> GetNotificationReceiver()
    {
        var managerId = await NotificationSettingsAcces.GetSelectedManagerId();

        if (managerId == null)
        {
            return NotFound("No notification receiver is configured.");
        }
        return Ok(new
        {
            managerId
        });
    }

    // DELETE: api/v2/accounts/1
    // Account verwijderen
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _accountService.DeleteAsync(id);

        if (!deleted)
            return NotFound();

        return Ok();
    }
}
