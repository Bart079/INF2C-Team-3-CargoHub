using Project.Encryption;
namespace Project.DataAccess;

public sealed class AccountAcces
{
    private const string _Table = "Account";

    private readonly IEncryptionService? _encryption;

    public AccountAcces(IEncryptionService encryption)
    {
        ArgumentNullException.ThrowIfNull(encryption);
        _encryption = encryption;
    }
    // Alleen voor de bestaande database tot de migratie in #151.
    private AccountAcces() { }
    public static AccountAcces ForLegacyDatabase() => new();

    // Gebruik dezelfde veldnamen bij lezen, schrijven en migreren.
    // Een kopie houdt het originele model van de aanroeper intact.
    private static AccountModel MapFields(AccountModel account, Func<string, string, string> transform)
    {
        return new AccountModel
        {
            AccountId = account.AccountId,
            Role = account.Role,
            Naam = transform(account.Naam, "Account.naam"),
            Email = transform(account.Email, "Account.email")
        };
    }

    private AccountModel ForStorage(AccountModel model) =>
        _encryption is null ? model : MapFields(model, (value, field) => _encryption.Encrypt(value, field));

    private AccountModel ForResponse(AccountModel model) =>
        _encryption is null ? model : MapFields(model, (value, field) => _encryption.Decrypt(value, field));
    public static void CreateTable(string? path = null)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                account_id INTEGER PRIMARY KEY AUTOINCREMENT,
                role TEXT NOT NULL,
                naam TEXT NOT NULL,
                email TEXT NOT NULL
            );";

        using var connection = DatabaseConnection.CreateConnection(path);
        connection.Open();
        connection.Execute(sql);
    }

    public static void DropTable(string? path = null)
    {
        string sql = $"DROP TABLE IF EXISTS {_Table};";

        using var connection = DatabaseConnection.CreateConnection(path);
        connection.Open();
        connection.Execute(sql);
        connection.Execute("VACUUM;");
    }

    public static void ResetDatabase(string? path = null)
    {
        DropTable(path);
        CreateTable(path);
    }

    public async Task<IEnumerable<AccountModel>> GetAll(string? path = null)
    {
        const string sql = @"
            SELECT
                account_id AS AccountId,
                role AS Role,
                naam AS Naam,
                email AS Email
            FROM Account;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        var accounts = await connection.QueryAsync<AccountModel>(sql);
        return accounts.Select(i => ForResponse(i)).ToArray();
    }

    public async Task<AccountModel?> GetById(int id, string? path = null)
    {
        const string sql = @"
            SELECT
                account_id AS AccountId,
                role AS Role,
                naam AS Naam,
                email AS Email
            FROM Account
            WHERE account_id = @id;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        
        var account = await connection.QueryFirstOrDefaultAsync<AccountModel>(sql, new { id });
        return account is null ? null : ForResponse(account);
    }

    public async Task<string?> GetRoleById(int id, string? path = null)
    {
        const string sql = @"
            SELECT role
            FROM Account
            WHERE account_id = @id;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QueryFirstOrDefaultAsync<string>(
            sql,
            new { id });
    }

        public async Task<IEnumerable<AccountModel>> GetByRole(string role, string? path = null)
    {
        const string sql = @"
            SELECT
                account_id AS AccountId,
                role AS Role,
                naam AS Naam,
                email AS Email
            FROM Account
            WHERE role = @Role;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();

        var roles = await connection.QueryAsync<AccountModel>(sql, new { Role = role });
        return roles.Select(i => ForResponse(i)).ToArray();
    }
    public async Task<AccountModel> Create(
        AccountModel model,
        string? path = null)
    {
        const string sql = @"
            INSERT INTO Account (role, naam, email)
            VALUES (@Role, @Naam, @Email);

            SELECT last_insert_rowid();";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        var id = await connection.QuerySingleAsync<int>(sql, ForStorage(model));

        return await GetById(id, path)
            ?? throw new InvalidOperationException(
                "Created account could not be retrieved.");
    }

    public async Task<bool> Update(
        int id,
        AccountModel model,
        string? path = null)
    {
        const string sql = @"
            UPDATE Account
            SET role = @Role,
                naam = @Naam,
                email = @Email
            WHERE account_id = @id;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();

        var parameters = new DynamicParameters(ForStorage(model));
        parameters.Add("id", id);

        var rowsAffected = await connection.ExecuteAsync(sql, parameters);
        return rowsAffected > 0;
    }

    public async Task<bool> Delete(int id, string? path = null)
    {
        const string sql = "DELETE FROM Account WHERE account_id = @id;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        var rowsAffected = await connection.ExecuteAsync(sql, new { id });
        return rowsAffected > 0;
    }
}