using Microsoft.AspNetCore.Mvc;
using Project.Logic.Interfaces;
using Microsoft.Extensions.Configuration;
using Project.Middleware;
namespace Project.Controllers;

[ApiController]
[Route("api/[controller]")]
[RequirePermission("emailtest")]
public class EmailTestController : ControllerBase
{
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;

    public EmailTestController(
        IEmailService emailService,
        IConfiguration configuration)
    {
        _emailService = emailService;
        _configuration = configuration;
    }

    [HttpPost]
    public async Task<IActionResult> SendTestEmail()
    {
        var recipient = _configuration["Smtp:Username"];

        if (string.IsNullOrWhiteSpace(recipient))
            return BadRequest("No test email address configured.");

        await _emailService.SendEmailAsync(
            recipient,
            "CargoHub test email",
            "Success! CargoHub can send emails.");

        return Ok("Test email sent!");
    }
}