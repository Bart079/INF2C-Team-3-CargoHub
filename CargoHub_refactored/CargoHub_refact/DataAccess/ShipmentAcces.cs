namespace Project.DataAccess;

public static class ShipmentAcces
{
    private static string _Table = "Shipment";

    public static void CreateTable(string path)
    {
        string sql = $@"
            CREATE TABLE IF NOT EXISTS {_Table} (
                shipment_id INTEGER PRIMARY KEY AUTOINCREMENT,
                order_id INTEGER NOT NULL REFERENCES ""Order""(order_id),
                reference TEXT NOT NULL,
                shipment_date DATETIME NOT NULL,
                shipment_type TEXT NOT NULL,
                shipment_status TEXT NOT NULL,
                status_updated_at DATETIME DEFAULT CURRENT_TIMESTAMP,
                carrier_name TEXT NOT NULL,
                shipping_method TEXT NOT NULL,
                payment_type TEXT NOT NULL,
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

    public static async Task<PaginationResponse<ShipmentModel>> GetAll(PaginationQuery? pagination = null)
    {
        const string sql = @"
            SELECT
                shipment_id AS ID,
                order_id AS Order_ID,
                reference AS Reference,
                shipment_date AS Shipment_Date,
                shipment_type AS Shipment_Type,
                shipment_status AS Shipment_Status,
                status_updated_at AS Status_Updated_At,
                carrier_name AS Carrier_Name,
                shipping_method AS Shipping_Method,
                payment_type AS Payment_Type,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Shipment;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await PaginationHelper.GetPageAsync<ShipmentModel>(
            connection,
            sql,
            pagination,
            updatedAtColumn: "Updated_At",
            idColumn: "ID");
    }

public static async Task<IEnumerable<ShipmentModel>> GetAllWithoutPaginationQuery()
{
            const string sql = @"
            SELECT
                shipment_id AS ID,
                order_id AS Order_ID,
                reference AS Reference,
                shipment_date AS Shipment_Date,
                shipment_type AS Shipment_Type,
                shipment_status AS Shipment_Status,
                status_updated_at AS Status_Updated_At,
                carrier_name AS Carrier_Name,
                shipping_method AS Shipping_Method,
                payment_type AS Payment_Type,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Shipment;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryAsync<ShipmentModel>(sql);
    }

    public static async Task<ShipmentModel?> GetById(int id)
    {
        const string sql = @"
            SELECT
                shipment_id AS ID,
                order_id AS Order_ID,
                reference AS Reference,
                shipment_date AS Shipment_Date,
                shipment_type AS Shipment_Type,
                shipment_status AS Shipment_Status,
                status_updated_at AS Status_Updated_At,
                carrier_name AS Carrier_Name,
                shipping_method AS Shipping_Method,
                payment_type AS Payment_Type,
                created_at AS Created_At,
                updated_at AS Updated_At
            FROM Shipment
            WHERE shipment_id = @id;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await connection.QueryFirstOrDefaultAsync<ShipmentModel>(sql, new { id });
    }

    public static async Task<ShipmentModel> Create(ShipmentModel model)
    {
        const string sql = @"
            INSERT INTO Shipment (
                order_id, reference, shipment_date, shipment_type,
                shipment_status, status_updated_at, carrier_name, shipping_method, payment_type,
                created_at, updated_at
            )
            VALUES (
                @Order_ID, @Reference, @Shipment_Date, @Shipment_Type,
                @Shipment_Status, CURRENT_TIMESTAMP, @Carrier_Name, @Shipping_Method, @Payment_Type,
                CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
            );

            SELECT last_insert_rowid();";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var id = await connection.QuerySingleAsync<int>(sql, model);

        return await GetById(id)
            ?? throw new InvalidOperationException(
                "Created shipment could not be retrieved.");
    }

    public static async Task<bool> Update(int shipmentId, ShipmentModel model)
    {
        const string sql = @"
            UPDATE Shipment
            SET order_id = @Order_ID,
                reference = @Reference,
                shipment_date = @Shipment_Date,
                shipment_type = @Shipment_Type,
                shipment_status = @Shipment_Status,       
                carrier_name = @Carrier_Name,
                shipping_method = @Shipping_Method,
                payment_type = @Payment_Type,
                updated_at = CURRENT_TIMESTAMP,
                status_updated_at = CASE
                    WHEN shipment_status <> @Shipment_Status
                    THEN CURRENT_TIMESTAMP
                    ELSE status_updated_at
                END
            WHERE shipment_id = @shipmentId;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var parameters = new DynamicParameters(model);
        parameters.Add("shipmentId", shipmentId);

        var rowsAffected = await connection.ExecuteAsync(sql, parameters);
        return rowsAffected > 0;
    }

    public static async Task<bool> Delete(int shipmentId)
    {
        const string sql = """
            DELETE FROM Shipment
            WHERE shipment_id = @shipmentId;
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();
        using var transaction = await connection.BeginTransactionAsync();

        try
        {
            await NotificationAcces.MarkAsDeleted(
                NotificationItemType.Shipment,
                shipmentId,
                connection,
                (SqliteTransaction)transaction);

            var rowsAffected = await connection.ExecuteAsync(
                sql, new { shipmentId }, transaction);

            await transaction.CommitAsync();

            return rowsAffected > 0;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public static async Task<PaginationResponse<int>> GetOrders(
        int shipmentId, PaginationQuery? pagination = null)
    {
        const string sql = @"
            SELECT o.order_id AS ID,
                   o.updated_at AS Updated_At
            FROM Shipment AS s
            INNER JOIN ""Order"" AS o ON o.order_id = s.order_id
            WHERE s.shipment_id = @shipmentId;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await PaginationHelper.GetPageAsync<int>(
            connection,
            sql,
            pagination,
            new { shipmentId },
            updatedAtColumn: "Updated_At",
            idColumn: "ID");
    }

    public static async Task<bool> UpdateOrders(
        int shipmentId,
        IEnumerable<int> orderIds)
    {
        ArgumentNullException.ThrowIfNull(orderIds);

        var orderId = orderIds.FirstOrDefault(id => id > 0);
        if (orderId == 0)
        {
            return false;
        }

        const string sql = @"
            UPDATE Shipment
            SET order_id = @orderId,
                updated_at = CURRENT_TIMESTAMP
            WHERE shipment_id = @shipmentId;";

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        var rowsAffected = await connection.ExecuteAsync(
            sql, new { shipmentId, orderId });
        return rowsAffected > 0;
    }


    public static async Task<PaginationResponse<ShipmentModel>> GetBlockages(
        DateTime checkFromDate,
        DateTime blockageCutoff,
        PaginationQuery? pagination = null)
    {
        const string sql = """
            SELECT
                s.shipment_id AS ID,
                s.order_id AS Order_ID,
                s.reference AS Reference,
                s.shipment_date AS Shipment_Date,
                s.shipment_type AS Shipment_Type,
                s.shipment_status AS Shipment_Status,
                s.status_updated_at AS Status_Updated_At,
                s.carrier_name AS Carrier_Name,
                s.shipping_method AS Shipping_Method,
                s.payment_type AS Payment_Type,
                s.created_at AS Created_At,
                s.updated_at AS Updated_At
            FROM Shipment s
            WHERE (s.status_updated_at >= @CheckFromDate
                AND s.status_updated_at <= @BlockageCutoff
                AND LOWER(s.shipment_status) != 'delivered')
            OR EXISTS (
                SELECT 1
                FROM Notification n
                WHERE n.itemtype = 'Shipment'
                AND n.item_id = s.shipment_id
                AND n.is_resolved = 0
            );
            """;

        using var connection = DatabaseConnection.CreateConnection();
        await connection.OpenAsync();

        return await PaginationHelper.GetPageAsync<ShipmentModel>(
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
