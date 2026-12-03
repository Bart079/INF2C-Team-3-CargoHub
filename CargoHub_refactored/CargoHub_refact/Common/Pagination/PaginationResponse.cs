public class PaginationResponse<T>
{
    public int Page { get; set; }
    public int Size { get; set; }

    public int TotalItems { get; set; }
    public int TotalPages { get; set; }

    public IEnumerable<T> Items { get; set; } = [];

    public static PaginationResponse<T> Empty(PaginationQuery? pagination = null)
    {
        pagination ??= new PaginationQuery();
        return new PaginationResponse<T>
        {
            Page = pagination.EffectivePage,
            Size = pagination.HasPagination ? pagination.EffectiveSize : 0,
            TotalItems = 0,
            TotalPages = 0,
            Items = []
        };
    }
}
