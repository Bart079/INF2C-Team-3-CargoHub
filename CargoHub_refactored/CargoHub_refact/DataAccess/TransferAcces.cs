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
                status_updated_at DATETIME DEFAULT CURRENT_TIMESTAMP,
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
                status_updated_at AS Status_Updated_At,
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

    public static async Task<IEnumerable<TransferModel>> GetAllWithoutPaginationQuery()
    {
        const string sql = @"
            SELECT
                transfer_id AS ID,
                reference AS Reference,
                from_location_id AS From_Location_ID,
                to_location_id AS To_Location_ID,
                transfer_status AS Transfer_Status,
                status_updated_at AS Status_Updated_At,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Transfer;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryAsync<TransferModel>(sql);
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
                status_updated_at AS Status_Updated_At,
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
                transfer_status, status_updated_at, created_at, updated_at
            )
            VALUES (
                @Reference, @From_Location_ID, @To_Location_ID,
                @Transfer_Status, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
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
                updated_at = CURRENT_TIMESTAMP,
                status_updated_at = CASE
                WHEN transfer_status <> @Transfer_Status
                THEN CURRENT_TIMESTAMP
                ELSE status_updated_at
            END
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
        const string sql = """
            DELETE FROM Transfer
            WHERE transfer_id = @id;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        try
        {
            await NotificationAcces.MarkAsDeleted(
                NotificationItemType.Transfer,
                id,
                connection,
                (SqliteTransaction)transaction);

            var rowsAffected = await connection.ExecuteAsync(
                sql, new { id }, transaction);

            await transaction.CommitAsync();

            return rowsAffected > 0;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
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
                status_updated_at AS Status_Updated_At,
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
                updated_at = CURRENT_TIMESTAMP,
                status_updated_at = CURRENT_TIMESTAMP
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


    public static async Task<PaginationResponse<TransferModel>> GetBlockages(
        DateTime checkFromDate,
        DateTime blockageCutoff,
        PaginationQuery? pagination = null)
    {
        const string sql = """
            SELECT
                t.transfer_id AS ID,
                t.reference AS Reference,
                t.from_location_id AS From_Location_ID,
                t.to_location_id AS To_Location_ID,
                t.transfer_status AS Transfer_Status,
                t.status_updated_at AS Status_Updated_At,
                t.created_at AS Created_At,
                t.updated_at AS Updated_At
            FROM Transfer t
            WHERE (t.status_updated_at >= @CheckFromDate
                AND t.status_updated_at <= @BlockageCutoff
                AND LOWER(t.transfer_status) != 'processed')
            OR EXISTS (
                SELECT 1
                FROM Notification n
                WHERE n.itemtype = 'Transfer'
                AND n.item_id = t.transfer_id
                AND n.is_resolved = 0
            );
            """;
        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await PaginationHelper.GetPageAsync<TransferModel>(
            connection,
            sql,
            pagination,
            new
            {
                CheckFromDate = checkFromDate,
                BlockageCutoff = blockageCutoff
            },
            updatedAtColumn: "Updated_At",
            idColumn: "ID");
    }
}