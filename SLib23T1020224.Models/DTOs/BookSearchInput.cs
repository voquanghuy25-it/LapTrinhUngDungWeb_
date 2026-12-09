namespace SLib23T1020224.Models.DTOs;

/// <summary>
/// Điều kiện tìm kiếm, lọc và phân trang danh sách đầu sách.
/// </summary>
public class BookSearchInput
{
    /// <summary>Trang cần hiển thị (bắt đầu từ 1).</summary>
    public int Page { get; set; } = 1;

    /// <summary>Số dòng trên mỗi trang.</summary>
    public int PageSize { get; set; } = 10;

    /// <summary>Giá trị cần tìm trong tên sách, phụ đề, ISBN hoặc tên tác giả; rỗng là không lọc.</summary>
    public string SearchValue { get; set; } = string.Empty;

    /// <summary>Lọc theo mã phân loại; 0 là không lọc.</summary>
    public int CategoryId { get; set; }

    /// <summary>Lọc theo mã nhà xuất bản; 0 là không lọc.</summary>
    public int PublisherId { get; set; }

    /// <summary>Lọc theo mã ngôn ngữ; 0 là không lọc.</summary>
    public int LanguageId { get; set; }

    /// <summary>
    /// Lọc theo tình trạng tồn kho:
    /// rỗng = tất cả, <c>available</c> = còn sách, <c>out_of_stock</c> = hết sách, <c>no_copies</c> = chưa có bản sao.
    /// </summary>
    public string StockStatus { get; set; } = string.Empty;
}