namespace Project.DataAccess;

public static class AccountAcces
{
    private const string _Table = "Account";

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

    public static async Task<IEnumerable<AccountModel>> GetAll(string? path = null)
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
        return await connection.QueryAsync<AccountModel>(sql);
    }

    public static async Task<AccountModel?> GetById(int id, string? path = null)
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
        return await connection.QueryFirstOrDefaultAsync<AccountModel>(sql, new { id });
    }

        public static async Task<IEnumerable<AccountModel>> GetByRole(string role, string? path = null)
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

        return await connection.QueryAsync<AccountModel>(
            sql,
            new { Role = role });
    }
    public static async Task<AccountModel> Create(
        AccountModel model,
        string? path = null)
    {
        const string sql = @"
            INSERT INTO Account (role, naam, email)
            VALUES (@Role, @Naam, @Email);

            SELECT last_insert_rowid();";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        var id = await connection.QuerySingleAsync<int>(sql, model);

        return await GetById(id, path)
            ?? throw new InvalidOperationException(
                "Created account could not be retrieved.");
    }

    public static async Task<bool> Update(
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

        var parameters = new DynamicParameters(model);
        parameters.Add("id", id);

        var rowsAffected = await connection.ExecuteAsync(sql, parameters);
        return rowsAffected > 0;
    }

    public static async Task<bool> Delete(int id, string? path = null)
    {
        const string sql = "DELETE FROM Account WHERE account_id = @id;";

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        var rowsAffected = await connection.ExecuteAsync(sql, new { id });
        return rowsAffected > 0;
    }
}