namespace Project.DataAccess;

public static class RateLimitConfigurationAcces
{
    private const string Columns = """
        id AS Id, method AS Method, route AS Route, user_id AS UserId,
        permit_limit AS PermitLimit, window_seconds AS WindowSeconds,
        segments_per_window AS SegmentsPerWindow
        """;

    public static async Task<IEnumerable<RateLimitConfigurationModel>> GetAll(string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QueryAsync<RateLimitConfigurationModel>(
            $"SELECT {Columns} FROM RateLimitConfiguration ORDER BY id;");
    }

    public static async Task<RateLimitConfigurationModel?> GetById(int id, string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<RateLimitConfigurationModel>(
            $"SELECT {Columns} FROM RateLimitConfiguration WHERE id = @Id;", new { Id = id });
    }

    // Haal eerst een specifieke configuratie op, anders de algemene endpointconfiguratie.
    public static async Task<RateLimitConfigurationModel?> GetApplicable(
        int userId, string method, string route, string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<RateLimitConfigurationModel>($"""
            SELECT {Columns}
            FROM RateLimitConfiguration
            WHERE method = @Method AND route = @Route
                AND (user_id = @UserId OR user_id IS NULL)
            ORDER BY user_id IS NULL
            LIMIT 1;
            """, new { UserId = userId, Method = method, Route = route });
    }

    public static async Task<bool> ApiKeyExists(int userId, string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM User WHERE user_id = @UserId);",
            new { UserId = userId });
    }

    public static async Task<RateLimitConfigurationModel> Create(
        RateLimitConfigurationModel model, string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.QuerySingleAsync<RateLimitConfigurationModel>($"""
            INSERT INTO RateLimitConfiguration
                (method, route, user_id, permit_limit, window_seconds, segments_per_window)
            VALUES (@Method, @Route, @UserId, @PermitLimit, @WindowSeconds, @SegmentsPerWindow)
            RETURNING {Columns};
            """, model);
    }

    public static async Task<bool> Update(int id, RateLimitConfigurationModel model, string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        var rowsAffected = await connection.ExecuteAsync("""
            UPDATE RateLimitConfiguration
            SET method = @Method, route = @Route, user_id = @UserId,
                permit_limit = @PermitLimit, window_seconds = @WindowSeconds,
                segments_per_window = @SegmentsPerWindow
            WHERE id = @Id;
            """, new
            {
                Id = id, model.Method, model.Route, model.UserId,
                model.PermitLimit, model.WindowSeconds, model.SegmentsPerWindow
            });
        return rowsAffected > 0;
    }

    public static async Task<bool> Delete(int id, string? path = null)
    {
        using var connection = DatabaseConnection.CreateConnection(path);
        await connection.OpenAsync();
        return await connection.ExecuteAsync(
            "DELETE FROM RateLimitConfiguration WHERE id = @Id;", new { Id = id }) > 0;
    }
}
