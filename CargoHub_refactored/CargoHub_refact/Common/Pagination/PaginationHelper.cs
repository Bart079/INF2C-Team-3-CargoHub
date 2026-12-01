using System.Data;

public static class PaginationHelper
{
    public static async Task<IEnumerable<T>> GetPagedAsync<T>(
        IDbConnection connection,
        string sql,
        PaginationQuery pagination,
        object? parameters = null)
    {
        var sqlParameters = new DynamicParameters(parameters);

        sqlParameters.Add("Size", pagination.Size);
        sqlParameters.Add("Offset", pagination.Offset);

        string pagedSql = $@"
            {sql.Trim().TrimEnd(';')}
            LIMIT @Size OFFSET @Offset;";

        return await connection.QueryAsync<T>(
            pagedSql,
            sqlParameters
        );
    }
}