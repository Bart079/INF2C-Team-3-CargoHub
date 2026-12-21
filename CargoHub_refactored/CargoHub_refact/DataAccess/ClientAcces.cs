using Project.Encryption;

namespace Project.DataAccess;

public sealed class ClientAcces
{
    private const string _Table = "Client";

    private readonly IEncryptionService? _encryption;

    public ClientAcces(IEncryptionService encryption)
    {
        ArgumentNullException.ThrowIfNull(encryption);
        _encryption = encryption;
    }

    // Alleen voor de bestaande database tot de migratie in #151.
    private ClientAcces() { }
    public static ClientAcces ForLegacyDatabase() => new();

    // Gebruik dezelfde veldnamen bij lezen, schrijven en migreren.
    // Een kopie houdt het originele model van de aanroeper intact.
    private static ClientModel MapFields(ClientModel client, Func<string, string, string> transform)
    {
        return new ClientModel
        {
            ID = client.ID,
            Name = transform(client.Name, "Client.name"),
            Address = transform(client.Address, "Client.address"),
            City = transform(client.City, "Client.city"),
            Zip_Code = transform(client.Zip_Code, "Client.zip_code"),
            Province = transform(client.Province, "Client.province"),
            Country = transform(client.Country, "Client.country"),
            Contact_Name = transform(client.Contact_Name, "Client.contact_name"),
            Contact_Phone = transform(client.Contact_Phone, "Client.contact_phone"),
            Contact_Email = transform(client.Contact_Email, "Client.contact_email"),
            Created_At = client.Created_At,
            Updated_At = client.Updated_At
        };
    }

    private ClientModel ForStorage(ClientModel model) =>
        _encryption is null ? model : MapFields(model, (value, field) => _encryption.Encrypt(value, field));

    private ClientModel ForResponse(ClientModel model) =>
        _encryption is null ? model : MapFields(model, (value, field) => _encryption.Decrypt(value, field));

    public static void CreateTable(string? path = null)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                client_id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                address TEXT NOT NULL,
                city TEXT NOT NULL,
                zip_code TEXT NOT NULL,
                province TEXT NOT NULL,
                country TEXT NOT NULL,
                contact_name TEXT NOT NULL,
                contact_phone TEXT NOT NULL,
                contact_email TEXT NOT NULL,
                created_at DATETIME DEFAULT CURRENT_TIMESTAMP,
                updated_at DATETIME DEFAULT CURRENT_TIMESTAMP

            );";

        using (var connection = DatabaseConnection.CreateConnection(path))
        {
            connection.Open();
            connection.Execute(sql);
        }
    }

    public static void DropTable(string? path = null)
    {
        string sql = $"DROP TABLE IF EXISTS {_Table}";
        using (var connection = DatabaseConnection.CreateConnection(path))
        {
            connection.Open();
            connection.Execute(sql);
            connection.Execute("VACUUM;");
        }
    }

    public static void ResetDatabase(string? path = null)
    {
        DropTable(path);
        CreateTable(path);
    }

    public async Task<PaginationResponse<ClientModel>> GetAll(PaginationQuery? pagination = null)
    {
        const string sql = @"
            SELECT
                client_id AS ID,
                name AS Name,
                address AS Address,
                city AS City,
                zip_code AS Zip_Code,
                province AS Province,
                country AS Country,
                contact_name AS Contact_Name,
                contact_phone AS Contact_Phone,
                contact_email AS Contact_Email,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Client";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var page = await PaginationHelper.GetPageAsync<ClientModel>(
            connection,
            sql,
            pagination,
            updatedAtColumn: "Updated_At",
            idColumn: "ID"
        );

        if (_encryption is not null)
            page.Items = page.Items.Select(ForResponse).ToArray();

        return page;
    }

    public async Task<ClientModel?> GetById(int id)
    {
        const string sql = @"
            SELECT
                client_id AS ID,
                name AS Name,
                address AS Address,
                city AS City,
                zip_code AS Zip_Code,
                province AS Province,
                country AS Country,
                contact_name AS Contact_Name,
                contact_phone AS Contact_Phone,
                contact_email AS Contact_Email,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Client
            WHERE client_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var client = await connection.QueryFirstOrDefaultAsync<ClientModel>(sql, new { id });
        return client is null ? null : ForResponse(client);
    }
    public async Task<ClientModel> Create(ClientModel model)
    {
        const string sql = @"
            INSERT INTO Client (
                name, address, city, zip_code,
                province, country, contact_name,
                contact_phone, contact_email,
                created_at, updated_at
            )
            VALUES (
                @Name, @Address, @City, @Zip_Code,
                @Province, @Country, @Contact_Name,
                @Contact_Phone, @Contact_Email,
                CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
            );

            SELECT last_insert_rowid();";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var id = await connection.QuerySingleAsync<int>(sql, ForStorage(model));

        return await GetById(id)
            ?? throw new InvalidOperationException(
                "Created client could not be retrieved.");
    }

    public async Task<bool> Update(int id, ClientModel model)
    {
        const string sql = @"
            UPDATE Client
            SET name = @Name,
                address = @Address,
                city = @City,
                zip_code = @Zip_Code,
                province = @Province,
                country = @Country,
                contact_name = @Contact_Name,
                contact_phone = @Contact_Phone,
                contact_email = @Contact_Email,
                updated_at = CURRENT_TIMESTAMP
            WHERE client_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();


        var parameters = new DynamicParameters(ForStorage(model));
        parameters.Add("id", id);

        var rowsAffected = await connection.ExecuteAsync(sql, parameters);
        return rowsAffected > 0;
    }
    public async Task<bool> Delete(int id)
    {
        const string sql = "DELETE FROM Client WHERE client_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var rowsAffected = await connection.ExecuteAsync(sql, new { id });
        return rowsAffected > 0;
    }
    
}