using Microsoft.AspNetCore.Mvc.ModelBinding;
public class PaginationQuery
{
    public int? Page { get; set; }
    public int? Size { get; set; }

    [BindNever]
    public bool HasPagination =>
        Page.HasValue || Size.HasValue;

    [BindNever]
    public int EffectivePage => Page ?? 1;
    [BindNever]
    public int EffectiveSize => Size ?? 20;

    [BindNever]
    public int Offset => (EffectivePage - 1) * EffectiveSize;
}