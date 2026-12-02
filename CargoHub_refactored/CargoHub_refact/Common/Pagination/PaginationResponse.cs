public class PaginationResponse<T>
{
    public int Page { get; set; }
    public int Size { get; set; }

    public int TotalItems { get; set; }
    public int TotalPages { get; set; }

    public IEnumerable<T> Items { get; set; } = [];
}
