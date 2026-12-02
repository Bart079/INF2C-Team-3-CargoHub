using System.Data;

public static class PaginationHelper
{
    public static async Task<IEnumerable<T>> GetPagedAsync<T>(
        IDbConnection connection,
        string sql,
        PaginationQuery? pagination = null,
        object? parameters = null,
        string? updatedAtColumn = null,
        string? idColumn = null)
    {
        pagination ??= new PaginationQuery();

        var hasFilteringOrSorting =
            pagination.From.HasValue ||
            pagination.To.HasValue ||
            !string.IsNullOrWhiteSpace(pagination.Sort);

        if (hasFilteringOrSorting &&
            (updatedAtColumn is null || idColumn is null))
        {
            throw new ArgumentException(
                "Filtering and sorting require configured updated_at and ID columns.");
        }

        var query = sql.Trim().TrimEnd(';');
        var sqlParameters = new DynamicParameters(parameters);

        if (idColumn is null)
        {
            if (!pagination.HasPagination)
                return await connection.QueryAsync<T>(sql, parameters);
        }
        else
        {
            query = $"SELECT * FROM ({query}) AS Results";

            var conditions = new List<string>();

            if (pagination.From.HasValue)
            {
                conditions.Add($"date(Results.{updatedAtColumn}) >= @From");
                sqlParameters.Add(
                    "From",
                    pagination.From.Value.ToString("yyyy-MM-dd"));
            }

            if (pagination.To.HasValue)
            {
                conditions.Add($"date(Results.{updatedAtColumn}) <= @To");
                sqlParameters.Add(
                    "To",
                    pagination.To.Value.ToString("yyyy-MM-dd"));
            }

            if (conditions.Count > 0)
                query += " WHERE " + string.Join(" AND ", conditions);

            if (!string.IsNullOrWhiteSpace(pagination.Sort))
            {
                var direction = pagination.Sort.ToLowerInvariant();
                if (direction != "asc" && direction != "desc")
                    throw new ArgumentException("Sort must be asc or desc.");

                query +=
                    $" ORDER BY Results.{updatedAtColumn} {direction.ToUpperInvariant()}," +
                    $" Results.{idColumn} ASC";
            }
            else
            {
                query += $" ORDER BY Results.{idColumn} ASC";
            }
        }

        if (pagination.HasPagination)
        {
            sqlParameters.Add("Size", pagination.EffectiveSize);
            sqlParameters.Add("Offset", pagination.Offset);
            query += " LIMIT @Size OFFSET @Offset";
        }

        return await connection.QueryAsync<T>(query, sqlParameters);
    }
}
