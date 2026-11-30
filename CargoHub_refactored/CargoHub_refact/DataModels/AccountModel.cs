public class AccountModel
{
	public int AccountId { get; set; }

	public string Role { get; set; } = string.Empty;

	public string Naam { get; set; } = string.Empty;

	public string Email { get; set; } = string.Empty;

	public AccountModel() { }

	public AccountModel(
		int accountId,
		string role,
		string naam,
		string email)
	{
		AccountId = accountId;
		Role = role;
		Naam = naam;
		Email = email;
	}
}
