namespace Project.DataAccess;

public static class NotificationSettingsAcces
{
    public static void CreateTable(string? path = null)
    {
        const string sql = 
            """
            CREATE TABLE IF NOT EXISTS NotificationSettings (
                setting_id INTEGER PRIMARY KEY CHECK (setting_id = 1),
                notification_manager_id INTEGER,
                FOREIGN KEY (notification_manager_id)
                    REFERENCES Account(account_id)
                    ON DELETE SET NULL
            );

            INSERT OR IGNORE INTO NotificationSettings
                (setting_id, notification_manager_id)
            VALUES (1, NULL);
            """;

        using var connection = DatabaseConnection.CreateConnection(path);
        connection.Open();
        connection.Execute(sql);
    }

    public static async Task<int?> GetSelectedManagerId(string? path = null)
    {
        const string sql = 
            """
            SELECT notification_manager_id
            FROM NotificationSettings
            WHERE setting_id = 1;
            """;

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<int?>(sql);
    }

    public static async Task<bool> SetSelectedManager(
        int managerId,
        string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            const string checkSql = 
                """
                SELECT COUNT(*)
                FROM Account
                WHERE account_id = @managerId
                    AND LOWER(role) = 'manager';
                """;

            var exists = await connection.ExecuteScalarAsync<int>(
                checkSql,
                new { managerId },
                transaction);

            if (exists == 0)
            {
                transaction.Rollback();
                return false;
            }

            const string updateSql = 
                """
                UPDATE NotificationSettings
                SET notification_manager_id = @managerId
                WHERE setting_id = 1;
                """;

            await connection.ExecuteAsync(
                updateSql,
                new { managerId },
                transaction);

            transaction.Commit();
            return true;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public static async Task<string?> GetSelectedManagerEmail(string? path = null)
    {
        const string sql = 
            """
            SELECT Account.email
            FROM NotificationSettings
            JOIN Account
                ON Account.account_id = NotificationSettings.notification_manager_id
            WHERE NotificationSettings.setting_id = 1
                AND LOWER(Account.role) = 'manager';
            """;

        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<string>(sql);
    }
}
