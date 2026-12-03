using Dapper;
using Microsoft.Data.Sqlite;

public class PaginationCoverageTests
{
    private const string Sql = """
        SELECT sample_id AS ID, parent_id AS Parent_ID, updated_at AS Updated_At
        FROM Sample
        WHERE parent_id = @parentId
        """;

    [Fact]
    public async Task GetPageAsync_WithoutPaging_ReturnsAllMatchingRowsAndMetadata()
    {
        using var connection = CreateDatabase();
        InsertRows(connection, 3, 1);
        InsertRows(connection, 2, 2);

        var result = await PaginationHelper.GetPageAsync<SampleRow>(
            connection, Sql, parameters: new { parentId = 1 },
            updatedAtColumn: "Updated_At", idColumn: "ID");

        Assert.Equal(1, result.Page);
        Assert.Equal(3, result.Size);
        Assert.Equal(3, result.TotalItems);
        Assert.Equal(1, result.TotalPages);
        Assert.Equal(3, result.Items.Count());
        Assert.All(result.Items, row => Assert.Equal(1, row.Parent_ID));
    }

    [Fact]
    public async Task GetPageAsync_CountsAfterFilteringButBeforePagination()
    {
        using var connection = CreateDatabase();
        InsertRows(connection, 25, 1);
        InsertRows(connection, 3, 2);
        connection.Execute("""
            INSERT INTO Sample(parent_id, updated_at)
            VALUES (1, '2026-01-01 00:00:00')
            """);

        var result = await PaginationHelper.GetPageAsync<SampleRow>(
            connection, Sql,
            new PaginationQuery
            {
                Page = 2,
                Size = 20,
                From = new DateOnly(2025, 1, 1),
                To = new DateOnly(2025, 1, 1),
                Sort = "desc"
            },
            parameters: new { parentId = 1 },
            updatedAtColumn: "Updated_At", idColumn: "ID");

        Assert.Equal(2, result.Page);
        Assert.Equal(20, result.Size);
        Assert.Equal(25, result.TotalItems);
        Assert.Equal(2, result.TotalPages);
        Assert.Equal(5, result.Items.Count());
        Assert.All(result.Items, row => Assert.Equal(1, row.Parent_ID));
        Assert.Equal(new[] { 21, 22, 23, 24, 25 },
            result.Items.Select(row => row.ID));
    }

    [Fact]
    public async Task GetPageAsync_WithNoMatchingRows_ReturnsZeroPages()
    {
        using var connection = CreateDatabase();
        InsertRows(connection, 2, 1);

        var result = await PaginationHelper.GetPageAsync<SampleRow>(
            connection, Sql,
            new PaginationQuery { Page = 1, Size = 20, From = new DateOnly(2030, 1, 1) },
            parameters: new { parentId = 1 },
            updatedAtColumn: "Updated_At", idColumn: "ID");

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalItems);
        Assert.Equal(0, result.TotalPages);
        Assert.Equal(20, result.Size);
    }

    [Fact]
    public async Task GetPagedAsync_WithoutPaging_ReturnsEveryMatchingRow()
    {
        using var connection = CreateDatabase();
        InsertRows(connection, 3, 1);
        InsertRows(connection, 2, 2);

        var rows = await PaginationHelper.GetPagedAsync<SampleRow>(
            connection, Sql, parameters: new { parentId = 1 },
            updatedAtColumn: "Updated_At", idColumn: "ID");

        Assert.Equal(3, rows.Count());
        Assert.All(rows, row => Assert.Equal(1, row.Parent_ID));
    }

    [Fact]
    public async Task GetPagedAsync_WithPaging_ReturnsSecondPage()
    {
        using var connection = CreateDatabase();
        InsertRows(connection, 22, 1);

        var rows = (await PaginationHelper.GetPagedAsync<SampleRow>(
            connection, Sql,
            new PaginationQuery { Page = 2, Size = 20 },
            parameters: new { parentId = 1 },
            updatedAtColumn: "Updated_At", idColumn: "ID")).ToList();

        Assert.Equal(new[] { 21, 22 }, rows.Select(row => row.ID));
    }

    [Fact]
    public async Task GetPageAsync_FilteringWithoutConfiguredColumns_ThrowsArgumentException()
    {
        using var connection = CreateDatabase();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            PaginationHelper.GetPageAsync<SampleRow>(
                connection, Sql,
                new PaginationQuery { From = new DateOnly(2025, 1, 1) },
                parameters: new { parentId = 1 }));

        Assert.Contains("updated_at", exception.Message);
    }

    [Fact]
    public async Task GetPageAsync_InvalidSortWithoutModelValidation_ThrowsArgumentException()
    {
        using var connection = CreateDatabase();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            PaginationHelper.GetPageAsync<SampleRow>(
                connection, Sql,
                new PaginationQuery { Sort = "invalid" },
                parameters: new { parentId = 1 },
                updatedAtColumn: "Updated_At", idColumn: "ID"));

        Assert.Contains("asc or desc", exception.Message);
    }

    [Fact]
    public void Empty_WithoutPaging_ReturnsEmptyMetadata()
    {
        var result = PaginationResponse<SampleRow>.Empty();

        Assert.Equal(1, result.Page);
        Assert.Equal(0, result.Size);
        Assert.Equal(0, result.TotalItems);
        Assert.Equal(0, result.TotalPages);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void Empty_WithPaging_PreservesRequestedPageAndSize()
    {
        var result = PaginationResponse<SampleRow>.Empty(
            new PaginationQuery { Page = 3, Size = 20 });

        Assert.Equal(3, result.Page);
        Assert.Equal(20, result.Size);
        Assert.Equal(0, result.TotalItems);
        Assert.Equal(0, result.TotalPages);
        Assert.Empty(result.Items);
    }

    private static SqliteConnection CreateDatabase()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.Execute("""
            CREATE TABLE Sample (
                sample_id INTEGER PRIMARY KEY AUTOINCREMENT,
                parent_id INTEGER NOT NULL,
                updated_at TEXT NOT NULL
            )
            """);
        return connection;
    }

    private static void InsertRows(SqliteConnection connection, int count, int parentId)
    {
        for (var index = 0; index < count; index++)
        {
            connection.Execute("""
                INSERT INTO Sample (parent_id, updated_at)
                VALUES (@parentId, '2025-01-01 12:00:00')
                """, new { parentId });
        }
    }

    public class SampleRow
    {
        public int ID { get; set; }
        public int Parent_ID { get; set; }
        public string Updated_At { get; set; } = "";
    }
}
