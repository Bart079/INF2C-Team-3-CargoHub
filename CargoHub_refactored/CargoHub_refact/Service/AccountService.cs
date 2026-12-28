using System.ComponentModel.DataAnnotations;
using Project.DataAccess;
using Project.Common;

public class AccountService(AccountAcces accounts) : IAccountService
{
    private static readonly HashSet<string> AllowedRoles =
        new(StringComparer.Ordinal)
        {
            "root",
            "admin",
            "user",
            "manager"
        };

    private static void ValidateAccount(AccountModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        ArgumentException.ThrowIfNullOrWhiteSpace(model.Role);
        if (!AllowedRoles.Contains(model.Role))
            throw new ArgumentException(
                "Role must be root, admin, user, or manager.",
                nameof(model.Role));

        ArgumentException.ThrowIfNullOrWhiteSpace(model.Naam);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Email);

        if (!new EmailAddressAttribute().IsValid(model.Email))
            throw new ArgumentException("Email address is invalid.", nameof(model));
    }

    public async Task<IEnumerable<AccountModel>> GetAllAsync()
    {
        return await accounts.GetAll();
    }

    public async Task<AccountModel?> GetByIdAsync(int id)
    {
        if (id <= 0)
            return null;

        return await accounts.GetById(id);
    }

    public async Task<AccountModel> CreateAsync(AccountModel model)
    {
        ValidateAccount(model);
        return await accounts.Create(model);
    }

    public async Task<bool> UpdateAsync(int id, AccountModel model)
    {
        if (id <= 0)
            return false;

        ValidateAccount(model);
        return await accounts.Update(id, model);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        if (id <= 0)
            return false;

        return await accounts.Delete(id);
    }
}
