namespace Project.Logic.Configuration;

public class SmtpOptions
{
    public bool Enable { get; set; } = false; //aan en uitzetten mail
    public string Host { get; set; } = string.Empty; //smpt adress emailprovider
    public int Port { get; set; } = 587; //verbinding port
    public string Username { get; set; } = string.Empty; // testacc
    public string Password { get; set; } = string.Empty; //appww
}