using Project.Encryption;
namespace Project.DataAccess;

public sealed class SupplierAcces
{
    private static string _Table = "Supplier";

    private readonly IEncryptionService? _encryption;

    public SupplierAcces(IEncryptionService encryption)
    {
        ArgumentNullException.ThrowIfNull(encryption);
        _encryption = encryption;
    }

    // Alleen voor de bestaande database tot de migratie in #151.
    private SupplierAcces() { }

    public static SupplierAcces ForLegacyDatabase() => new();

    // Gebruik dezelfde veldnamen bij lezen, schrijven en migreren.
    // Een kopie houdt het originele model van de aanroeper intact.
    private static SupplierModel MapFields(SupplierModel supplier, Func<string, string, string> transform)
    {
        return new SupplierModel
        {
            ID = supplier.ID,
            Code = supplier.Code,
            Name = transform(supplier.Name, "Supplier.name"),
            Address = transform(supplier.Address, "Supplier.address"),
            City = transform(supplier.City, "Supplier.city"),
            Zip_Code = transform(supplier.Zip_Code, "Supplier.zip_code"),
            Province = transform(supplier.Province, "Supplier.province"),
            Country = transform(supplier.Country, "Supplier.country"),
            Contact_Name = transform(supplier.Contact_Name, "Supplier.contact_name"),
            Phone_Number = transform(supplier.Phone_Number, "Supplier.phone_number"),
            Reference = supplier.Reference,
            Created_At = supplier.Created_At,
            Updated_At = supplier.Updated_At
        };
    }

    private SupplierModel ForStorage(SupplierModel model) =>
        _encryption is null ? model : MapFields(model, (value, field) => _encryption.Encrypt(value, field));

    private SupplierModel ForResponse(SupplierModel model) =>
        _encryption is null ? model : MapFields(model, (value, field) => _encryption.Decrypt(value, field));


    public static bool ValidateById(long id)
    {
        const string sql = """
            SELECT NOT EXISTS(
                SELECT 1 FROM Supplier WHERE supplier_id = @id
            );
            """;

        using var connection = DatabaseConnection.CreateConnection();
        connection.Open();
        return connection.QuerySingle<bool>(sql, new { id });
    }

    public static void CreateTable(string path)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                supplier_id INTEGER PRIMARY KEY AUTOINCREMENT,
                code TEXT NOT NULL,
                name TEXT NOT NULL,
                address TEXT NOT NULL,
                city TEXT NOT NULL,
                zip_code TEXT NOT NULL,
                province TEXT NOT NULL,
                country TEXT NOT NULL,
                contact_name TEXT NOT NULL,
                phone_number TEXT NOT NULL,
                reference TEXT NOT NULL,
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



    public async Task<PaginationResponse<SupplierModel>> GetAll(PaginationQuery? pagination = null)
    {
        const string sql = @"
            SELECT
                supplier_id AS ID,
                code AS Code,
                name AS Name,
                address AS Address,
                city AS City,
                zip_code AS Zip_Code,
                province AS Province,
                country AS Country,
                contact_name AS Contact_Name,
                phone_number AS Phone_Number,
                reference AS Reference,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Supplier;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var page = await PaginationHelper.GetPageAsync<SupplierModel>(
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

    public async Task<SupplierModel?> GetById(int id)
    {
        const string sql = @"
            SELECT
                supplier_id AS ID,
                code AS Code,
                name AS Name,
                address AS Address,
                city AS City,
                zip_code AS Zip_Code,
                province AS Province,
                country AS Country,
                contact_name AS Contact_Name,
                phone_number AS Phone_Number,
                reference AS Reference,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Supplier
            WHERE supplier_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var supplier = await connection.QueryFirstOrDefaultAsync<SupplierModel>(sql, new { id });
        return supplier is null ? null : ForResponse(supplier);
    }


    public async Task<SupplierModel> Create(SupplierModel model)
    {
        const string sql = @"
            INSERT INTO Supplier (
            code, name, address, city, zip_code, 
            province, country, contact_name, 
            phone_number, reference, 
            created_at, updated_at
        )
        VALUES (
            @Code, @Name, @Address, @City, @Zip_Code,
            @Province, @Country, @Contact_Name,
            @Phone_Number, @Reference,
            CURRENT_TIMESTAMP, CURRENT_TIMESTAMP        
        );
        
        SELECT last_insert_rowid()";


        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var id = await connection.QuerySingleAsync<long>(sql, ForStorage(model));

        return await GetById(checked((int)id))
            ?? throw new InvalidOperationException(
                "Created supplier could not be retrieved.");
    }


    public async Task<bool> Update( int id, SupplierModel model)
    {
        const string sql = @"
            UPDATE Supplier
            SET code = @Code,
                name = @Name,
                address = @Address,
                city = @City,
                zip_code = @Zip_Code,
                province = @Province,
                country = @Country,
                contact_name = @Contact_Name,
                phone_number = @Phone_Number,
                reference = @Reference,
                updated_at = CURRENT_TIMESTAMP
            WHERE supplier_id = @id;";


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
            DELETE FROM Supplier
            WHERE supplier_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var rowsAffected = await connection.ExecuteAsync(sql, new { id});

        return rowsAffected > 0;
    }
}