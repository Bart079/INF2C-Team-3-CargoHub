using System.Data;

public static class PaginationHelper
{
    public static async Task<IEnumerable<T>> GetPagedAsync<T>(
        IDbConnection connection,
        string sql,
        PaginationQuery? pagination = null,
        object? parameters = null)
    {
        if (pagination is null || !pagination.HasPagination)
        {
            return await connection.QueryAsync<T>(sql, parameters);
        }

        var sqlParameters = new DynamicParameters(parameters);

        sqlParameters.Add("Size", pagination.EffectiveSize);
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