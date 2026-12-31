using Project.Encryption;

namespace Project.DataAccess;

public sealed class WarehouseAcces
{
    private static string _Table = "Warehouse";
    private readonly IEncryptionService? _encryption;
    public WarehouseAcces(IEncryptionService encryption)
    {
        ArgumentNullException.ThrowIfNull(encryption);
        _encryption = encryption;
    }

    // Alleen voor de bestaande database tot de migratie in #151.
    private WarehouseAcces() { }
    public static WarehouseAcces ForLegacyDatabase() => new();

    // Gebruik dezelfde veldnamen bij lezen, schrijven en migreren.
    // Een kopie houdt het originele model van de aanroeper intact.
    private static WarehouseModel MapFields(WarehouseModel warehouse, Func<string, string, string> transform)
    {
        return new WarehouseModel
        {
            ID = warehouse.ID,
            Code = warehouse.Code,
            Name = transform(warehouse.Name, "Warehouse.name"),
            Address = transform(warehouse.Address, "Warehouse.address"),
            City = transform(warehouse.City, "Warehouse.city"),
            Zip_Code = transform(warehouse.Zip_Code, "Warehouse.zip_code"),
            Province = transform(warehouse.Province, "Warehouse.province"),
            Country = transform(warehouse.Country, "Warehouse.country"),
            Contact_Name = transform(warehouse.Contact_Name, "Warehouse.contact_name"),
            Contact_Phone = transform(warehouse.Contact_Phone, "Warehouse.contact_phone"),
            Contact_Email = transform(warehouse.Contact_Email, "Warehouse.contact_email"),
            Created_At = warehouse.Created_At,
            Updated_At = warehouse.Updated_At
        };
    }

    private WarehouseModel ForStorage(WarehouseModel model) =>
        _encryption is null ? model : MapFields(model, (value, field) => _encryption.Encrypt(value, field));

    private WarehouseModel ForResponse(WarehouseModel model) =>
        _encryption is null ? model : MapFields(model, (value, field) => _encryption.Decrypt(value, field));

    public static void CreateTable(string path)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                warehouse_id INTEGER PRIMARY KEY AUTOINCREMENT,
                code TEXT NOT NULL,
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

    public static void DropTable(string path)
    {
        string sql = $"DROP TABLE IF EXISTS {_Table}";
        using (var connection = DatabaseConnection.CreateConnection(path))
        {
            connection.Open();
            connection.Execute(sql);
            connection.Execute("VACUUM;");
        }
    }

    public static void ResetDatabase(string path)
    {
        DropTable(path);
        CreateTable(path);
    }

    public async Task<PaginationResponse<WarehouseModel>> GetAll(PaginationQuery? pagination = null)
    {
        const string sql = @"
            SELECT
                warehouse_id AS ID,
                code AS Code,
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
            FROM Warehouse;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var page = await PaginationHelper.GetPageAsync<WarehouseModel>(
            connection,
            sql,
            pagination,
            updatedAtColumn: "Updated_At",
            idColumn: "ID");
        
        if (_encryption is not null)
            page.Items = page.Items.Select(ForResponse).ToArray();

        return page;
    }


    public async Task<WarehouseModel?> GetById(int id)
    {
        const string sql = @"
            SELECT
                warehouse_id AS ID,
                code AS Code,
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
            FROM Warehouse
            WHERE warehouse_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var warehouse = await connection.QueryFirstOrDefaultAsync<WarehouseModel>(sql, new { id });
        return warehouse is null ? null : ForResponse(warehouse);
    }

    public async Task<WarehouseModel> Create(WarehouseModel model)
    {
        const string sql = @"
            INSERT INTO Warehouse (
                code, name, address, city, zip_code,
                province, country, contact_name,
                contact_phone, contact_email,
                created_at, updated_at
            )
            VALUES (
                @Code, @Name, @Address, @City, @Zip_Code,
                @Province, @Country, @Contact_Name,
                @Contact_Phone, @Contact_Email,
                CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
            );

            SELECT last_insert_rowid();";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var id = await connection.QuerySingleAsync<long>(sql, ForStorage(model));

        return await GetById(checked((int)id))
            ?? throw new InvalidOperationException(
                "Created warehouse could not be retrieved.");
    }

    public async Task<bool> Update(int id, WarehouseModel model)
    {
        const string sql = @"
            UPDATE Warehouse
            SET code = @Code,
                name = @Name,
                address = @Address,
                city = @City,
                zip_code = @Zip_Code,
                province = @Province,
                country = @Country,
                contact_name = @Contact_Name,
                contact_phone = @Contact_Phone,
                contact_email = @Contact_Email,
                updated_at = CURRENT_TIMESTAMP
            WHERE warehouse_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var parameters = new DynamicParameters(ForStorage(model));
        parameters.Add("id", id);

        var rowsAffected = await connection.ExecuteAsync(sql, parameters);

        return rowsAffected > 0;
    }

    public async Task<bool> Delete(int id)
    {
        const string sql = @"
            DELETE FROM Warehouse
            WHERE warehouse_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var rowsAffected = await connection.ExecuteAsync(sql, new { id });

        return rowsAffected > 0;
    }
}