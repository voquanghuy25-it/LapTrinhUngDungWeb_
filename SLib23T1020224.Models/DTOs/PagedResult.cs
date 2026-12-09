namespace SLib23T1020224.Models.DTOs;

/// <summary>
/// Kết quả truy vấn có phân trang.
/// </summary>
/// <typeparam name="T">Kiểu dữ liệu của mỗi dòng.</typeparam>
public class PagedResult<T>
{
    /// <summary>Các dòng dữ liệu của trang hiện tại.</summary>
    public IEnumerable<T> Items { get; set; } = Enumerable.Empty<T>();

    /// <summary>Tổng số dòng thỏa điều kiện (trên tất cả các trang).</summary>
    public int TotalCount { get; set; }

    /// <summary>Trang hiện tại (bắt đầu từ 1).</summary>
    public int Page { get; set; } = 1;

    /// <summary>Số dòng trên mỗi trang.</summary>
    public int PageSize { get; set; } = 10;

    /// <summary>Tổng số trang.</summary>
    public int PageCount => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}