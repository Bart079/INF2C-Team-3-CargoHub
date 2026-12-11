namespace Project.DataAccess;

public static class Item_typeAcces
{
    private static string _Table = "Item_type";

    public static async Task<PaginationResponse<ItemTypeModel>> GetAll(PaginationQuery? pagination = null)
    {
        const string sql = """
            SELECT
                item_type_id AS ID,
                name AS Name,
                description AS Description,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Item_type;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        return await PaginationHelper.GetPageAsync<ItemTypeModel>(
            connection,
            sql,
            pagination,
            updatedAtColumn: "Updated_At",
            idColumn: "ID");
    }

    public static async Task<ItemTypeModel?> GetById(int id)
    {
        const string sql = """
            SELECT
                item_type_id AS ID,
                name AS Name,
                description AS Description,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Item_type
            WHERE item_type_id = @id;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        return await connection.QueryFirstOrDefaultAsync<ItemTypeModel>(sql, new { id });
    }

    public static async Task<ItemTypeModel> Create(ItemTypeModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        const string sql = """
            INSERT INTO Item_type (name, description, created_at, updated_at)
            VALUES (@Name, @Description, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP);
            SELECT last_insert_rowid();
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var id = await connection.QuerySingleAsync<int>(sql, model);
        return await GetById(id)
            ?? throw new InvalidOperationException("Created item type could not be retrieved.");
    }

    public static async Task<bool> Update(int id, ItemTypeModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        const string sql = """
            UPDATE Item_type
            SET name = @Name,
                description = @Description,
                updated_at = CURRENT_TIMESTAMP
            WHERE item_type_id = @id;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var parameters = new DynamicParameters(model);
        parameters.Add("id", id);
        return await connection.ExecuteAsync(sql, parameters) > 0;
    }

    public static async Task<bool> Delete(int id)
    {
        const string sql = "DELETE FROM Item_type WHERE item_type_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        return await connection.ExecuteAsync(sql, new { id }) > 0;
    }

    public static async Task<PaginationResponse<ItemModel>> GetItems(
        int id, PaginationQuery? pagination = null)
    {
        const string sql = """
            SELECT
                item_id AS ID,
                code AS Code,
                description AS Description,
                barcode AS Barcode,
                model_number AS Model_Number,
                commodity_code AS Commodity_Code,
                unit_weight AS Unit_Weight,
                item_line_id AS Item_Line_ID,
                item_group_id AS Item_Group_ID,
                item_type_id AS Item_Type_ID,
                min_purchase_quantity AS Min_Purchase_Quantity,
                case_size AS Case_Size,
                packaging_type AS Packaging_Type,
                order_multiple AS Order_Multiple,
                supplier_id AS Supplier_ID,
                supplier_sku AS Supplier_SKU,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Item
            WHERE item_type_id = @id;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        return await PaginationHelper.GetPageAsync<ItemModel>(
            connection,
            sql,
            pagination,
            new { id },
            updatedAtColumn: "Updated_At",
            idColumn: "ID");
    }

    public static bool ValidateById(long id)
    {
        const string sql = """
            SELECT NOT EXISTS(
                SELECT 1 FROM Item_type WHERE item_type_id = @id
            );
            """;

        using var connection = DatabaseConnection.CreateConnection();
        connection.Open();
        return connection.QuerySingle<bool>(sql, new { id });
    }

    public static bool ValidatedByName(string name, int? excludeId = null)
    {
        const string sql = """
            SELECT EXISTS(
                SELECT 1
                FROM Item_type
                WHERE name = @name
                AND (@excludeId IS NULL OR item_type_id != @excludeId)
            );
            """;

        using var connection = DatabaseConnection.CreateConnection();
        connection.Open();
        return connection.QuerySingle<bool>(sql, new { name, excludeId });
    }

    public static void CreateTable(string path)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                item_type_id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                description TEXT NOT NULL,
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
}