using System.Data;

namespace Project.DataAccess;

public static class TransferAcces
{
    private static string _Table = "Transfer";


    public static void CreateTable(string path)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                transfer_id INTEGER PRIMARY KEY AUTOINCREMENT,
                reference TEXT NOT NULL,
                from_location_id INTEGER NOT NULL REFERENCES Location(location_id),
                to_location_id INTEGER NOT NULL REFERENCES Location(location_id),
                transfer_status TEXT NOT NULL,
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


    public static async Task<PaginationResponse<TransferModel>> GetAll(PaginationQuery? pagination = null)
    {
        const string sql = @"
            SELECT
                transfer_id AS ID,
                reference AS Reference,
                from_location_id AS From_Location_ID,
                to_location_id AS To_Location_ID,
                transfer_status AS Transfer_Status,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Transfer;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await PaginationHelper.GetPageAsync<TransferModel>(
            connection,
            sql,
            pagination,
            updatedAtColumn: "Updated_At",
            idColumn: "ID");
    }

    public static async Task<TransferModel?> GetById(int id)
    {
        const string sql = @"
            SELECT
                transfer_id AS ID,
                reference AS Reference,
                from_location_id AS From_Location_ID,
                to_location_id AS To_Location_ID,
                transfer_status AS Transfer_Status,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Transfer
            WHERE transfer_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryFirstOrDefaultAsync<TransferModel>(
            sql, new { id });
    }

    public static async Task<TransferModel> Create(TransferModel model)
    {
        const string sql = @"
            INSERT INTO Transfer (
                reference, from_location_id, to_location_id,
                transfer_status, created_at, updated_at
            )
            VALUES (
                @Reference, @From_Location_ID, @To_Location_ID,
                @Transfer_Status, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
            );

            SELECT last_insert_rowid();";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var id = await connection.QuerySingleAsync<int>(sql, model);

        return await GetById(id)
            ?? throw new InvalidOperationException(
                "Created transfer could not be retrieved.");
    }

    public static async Task<bool> Update(int id, TransferModel model)
    {
        const string sql = @"
            UPDATE Transfer
            SET reference = @Reference,
                from_location_id = @From_Location_ID,
                to_location_id = @To_Location_ID,
                transfer_status = @Transfer_Status,
                updated_at = CURRENT_TIMESTAMP
            WHERE transfer_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var parameters = new DynamicParameters(model);
        parameters.Add("id", id);

        var rowsAffected = await connection.ExecuteAsync(sql, parameters);
        return rowsAffected > 0;
    }

    public static async Task<bool> Delete(int id)
    {
        const string sql = @"
            DELETE FROM Transfer
            WHERE transfer_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var rowsAffected = await connection.ExecuteAsync(sql, new { id });
        return rowsAffected > 0;
    }

    public static async Task<PaginationResponse<TransferItemModel>> GetItems(
        int id, PaginationQuery? pagination = null)
    {
        const string sql = @"
            SELECT
                transfer_item_id AS ID,
                transfer_id AS Transfer_ID,
                item_id AS Item_ID,
                amount AS Amount
            FROM Transfer_item
            WHERE transfer_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await PaginationHelper.GetPageAsync<TransferItemModel>(
            connection,
            sql,
            pagination,
            new { id },
            idColumn: "ID");
    }

    public static async Task<TransferModel?> GetById(
        int id,
        IDbConnection connection,
        IDbTransaction transaction)
    {
        const string transferSql = @"
            SELECT
                transfer_id AS ID,
                reference AS Reference,
                from_location_id AS From_Location_ID,
                to_location_id AS To_Location_ID,
                transfer_status AS Transfer_Status,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Transfer
            WHERE transfer_id = @id;";

        return await connection.QuerySingleOrDefaultAsync<TransferModel>(
            transferSql, new { id }, transaction);
    }

    public static async Task<bool> TryMarkProcessed(
        int id,
        IDbConnection connection,
        IDbTransaction transaction)
    {
        const string sql = @"
            UPDATE Transfer
            SET transfer_status = 'processed',
                updated_at = CURRENT_TIMESTAMP
            WHERE transfer_id = @id
                AND lower(transfer_status) = 'scheduled';";

        return await connection.ExecuteAsync(sql, new { id }, transaction) == 1;
    }

    public static async Task<(bool FromExists, bool ToExists)> GetLocationExistenceAsync(
        int fromLocationId, int toLocationId)
    {
        const string sql = """
            SELECT
                EXISTS(SELECT 1 FROM Location WHERE location_id = @fromLocationId),
                EXISTS(SELECT 1 FROM Location WHERE location_id = @toLocationId);
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        var result = await connection.QuerySingleAsync<(long From, long To)>(
            sql, new { fromLocationId, toLocationId });
        return (result.From != 0, result.To != 0);
    }
}