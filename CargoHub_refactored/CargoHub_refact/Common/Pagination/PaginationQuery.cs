using Microsoft.AspNetCore.Mvc.ModelBinding;
public class PaginationQuery
{
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 20;

    [BindNever]
    public int Offset => (Page - 1) * Size;
}