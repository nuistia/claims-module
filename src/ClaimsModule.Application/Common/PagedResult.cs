namespace ClaimsModule.Application.Common;

/// <summary>One page of a list, with the total count for the paginator (spec 11.1).</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
