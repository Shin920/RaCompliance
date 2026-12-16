using Microsoft.EntityFrameworkCore;

namespace RaCompliance.Web.Support;

/// <summary>목록 페이지 정보. 화면은 Pages/Shared/_Pager.cshtml</summary>
public record Pager(int Current, int TotalPages, int TotalCount)
{
    public const int PageSize = 20;

    public static readonly Pager Empty = new(1, 1, 0);

    public Func<int, string?> Url { get; init; } = _ => null;

    /// <summary>현재 페이지 주변 번호(최대 5개)</summary>
    public IEnumerable<int> Numbers()
    {
        var first = Math.Max(1, Math.Min(Current - 2, TotalPages - 4));
        return Enumerable.Range(first, Math.Min(5, TotalPages));
    }

    /// <summary>정렬된 쿼리에서 요청한 페이지만 조회. 범위를 벗어나면 가까운 페이지로 맞춤</summary>
    public static async Task<(List<T> Items, Pager Pager)> LoadAsync<T>(IQueryable<T> ordered, int page)
    {
        var total = await ordered.CountAsync();
        var pages = Math.Max(1, (total + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 1, pages);
        var items = await ordered.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();
        return (items, new Pager(page, pages, total));
    }
}
