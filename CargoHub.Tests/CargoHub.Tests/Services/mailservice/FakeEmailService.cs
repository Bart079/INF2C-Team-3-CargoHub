using Project.Logic.Interfaces;

namespace CargoHub.Tests.Fakes;

public class FakeEmailService : IEmailService
{
    public List<EmailMessage> SentEmails { get; } = new();
    public int? FailOnCall { get; set; }
    private int _callCount = 0;

    public Task SendEmailAsync(
        string recipient,
        string subject,
        string body)
    {
        _callCount++;

        if (_callCount == FailOnCall)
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