namespace Project.Logic.Configuration;

public class SmtpOptions
{
    public string Host { get; set; } = string.Empty; //smpt adress emailprovider
    public int Port { get; set; } //verbinding port
    public string Username { get; set; } = string.Empty; // testacc
    public string Password { get; set; } = string.Empty; //appww
}