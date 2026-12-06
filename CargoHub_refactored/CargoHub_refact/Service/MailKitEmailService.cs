using MailKit;
using MailKit.Net.Smtp;
using MimeKit;
using Project.Logic.Configuration;
using Project.Logic.Interfaces;
using Microsoft.Extensions.Options;

namespace Project.Logic.Services;

public class MailKitEmailService : IEmailService
{
    private readonly SmtpOptions _smtpOptions;

    public MailKitEmailService(IOptions<SmtpOptions> smtpOptions)
    {
        _smtpOptions = smtpOptions.Value;
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body)
    {
        var email = new MimeMessage();

        email.From.Add(
            new MailboxAddress("CargoHub", _smtpOptions.Username));

        email.To.Add(MailboxAddress.Parse(recipient));

        email.Subject = subject;

        email.Body = new TextPart("plain")
        {
            Text = body
        };

        using var smtp = new SmtpClient();

        await smtp.ConnectAsync(
            _smtpOptions.Host,
            _smtpOptions.Port,
            MailKit.Security.SecureSocketOptions.StartTls);

        await smtp.AuthenticateAsync(
            _smtpOptions.Username,
            _smtpOptions.Password);

        await smtp.SendAsync(
            new SendRequest(email),
            CancellationToken.None);

        await smtp.DisconnectAsync(true);
    }
}