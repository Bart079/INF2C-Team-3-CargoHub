using Project.Logic.Interfaces;

namespace CargoHub.Tests.Fakes;

public class FakeEmailService : IEmailService
{
    public List<EmailMessage> SentEmails { get; } = new();
    public bool ShouldFail { get; set; }

    public Task SendEmailAsync(
        string recipient,
        string subject,
        string body)
    {
        if (ShouldFail)
        {
            throw new Exception("Email sending failed.");
        }

        SentEmails.Add(new EmailMessage
        {
            Recipient = recipient,
            Subject = subject,
            Body = body
        });

        return Task.CompletedTask;
    }
}

public class EmailMessage
{
    public string Recipient { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
}