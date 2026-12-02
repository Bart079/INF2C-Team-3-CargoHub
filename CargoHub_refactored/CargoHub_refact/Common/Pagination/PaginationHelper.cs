using System.Data;

public static class PaginationHelper
{
    // Bestaande methode behouden voor compatibiliteit.
    public static async Task<IEnumerable<T>> GetPagedAsync<T>(
        IDbConnection connection,
        string sql,
        PaginationQuery? pagination = null,
        object? parameters = null,
        string? updatedAtColumn = null,
        string? idColumn = null)
    {
        pagination ??= new PaginationQuery();

        var (query, sqlParameters) = BuildQuery(
            sql, pagination, parameters,
            updatedAtColumn, idColumn);

        if (pagination.HasPagination)
        {
            sqlParameters.Add("Size", pagination.EffectiveSize);
            sqlParameters.Add("Offset", pagination.Offset);

            query += " LIMIT @Size OFFSET @Offset";
        }

        return await connection.QueryAsync<T>(
            query, sqlParameters);
    }

    // Nieuwe methode: records + pagination-metadata.
    public static async Task<PaginationResponse<T>> GetPageAsync<T>(
        IDbConnection connection,
        string sql,
        PaginationQuery? pagination = null,
        object? parameters = null,
        string? updatedAtColumn = null,
        string? idColumn = null)
    {
        pagination ??= new PaginationQuery();

        var (query, sqlParameters) = BuildQuery(
            sql, pagination, parameters,
            updatedAtColumn, idColumn);

        // Tel na filtering, maar vóór paging.
        var countSql = $@"
            SELECT COUNT(*)
            FROM ({query}) AS CountResults";

        var totalItems = await connection.ExecuteScalarAsync<int>(
            countSql, sqlParameters);

        if (pagination.HasPagination)
        {
            sqlParameters.Add("Size", pagination.EffectiveSize);
            sqlParameters.Add("Offset", pagination.Offset);

            query += " LIMIT @Size OFFSET @Offset";
        }

        var items = (await connection.QueryAsync<T>(
            query, sqlParameters)).ToList();

        var size = pagination.HasPagination
            ? pagination.EffectiveSize
            : totalItems;

        var totalPages = pagination.HasPagination
            ? (int)Math.Ceiling(
                (double)totalItems / pagination.EffectiveSize)
            : totalItems > 0 ? 1 : 0;

        return new PaginationResponse<T>
        {
            Page = pagination.HasPagination
                ? pagination.EffectivePage
                : 1,
            Size = size,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Items = items
        };
    }

    // Gedeelde SQL-opbouw voor beide methodes.
    private static (string Query, DynamicParameters Parameters)
        BuildQuery(
            string sql,
            PaginationQuery pagination,
            object? parameters,
            string? updatedAtColumn,
            string? idColumn)
    {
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
            return (query, sqlParameters);

        query = $"SELECT * FROM ({query}) AS Results";

        var conditions = new List<string>();

        if (pagination.From.HasValue)
        {
            conditions.Add(
                $"date(Results.{updatedAtColumn}) >= @From");

            sqlParameters.Add(
                "From",
                pagination.From.Value.ToString("yyyy-MM-dd"));
        }

        if (pagination.To.HasValue)
        {
            conditions.Add(
                $"date(Results.{updatedAtColumn}) <= @To");

            sqlParameters.Add(
                "To",
                pagination.To.Value.ToString("yyyy-MM-dd"));
        }

        if (conditions.Count > 0)
        {
            query += " WHERE " +
                string.Join(" AND ", conditions);
        }

        if (!string.IsNullOrWhiteSpace(pagination.Sort))
        {
            var direction = pagination.Sort.ToLowerInvariant();

            if (direction != "asc" && direction != "desc")
            {
                throw new ArgumentException(
                    "Sort must be asc or desc.");
            }

            query +=
                $" ORDER BY Results.{updatedAtColumn} {direction.ToUpperInvariant()}," +
                $" Results.{idColumn} ASC";
        }
        else
        {
            query += $" ORDER BY Results.{idColumn} ASC";
        }

        return (query, sqlParameters);
    }
}
