namespace SLib23T1020224.Models.DTOs;

/// <summary>
/// Điều kiện tìm kiếm, lọc và phân trang danh sách độc giả.
/// </summary>
public class MemberSearchInput
{
    /// <summary>Trang cần hiển thị (bắt đầu từ 1).</summary>
    public int Page { get; set; } = 1;

    /// <summary>Số dòng trên mỗi trang.</summary>
    public int PageSize { get; set; } = 10;

    /// <summary>Tên độc giả cần tìm (tìm tương đối, chứa chuỗi này); rỗng là không lọc.</summary>
    public string SearchValue { get; set; } = string.Empty;

    /// <summary>Lọc theo mã loại độc giả; 0 là không lọc.</summary>
    public int MemberTypeId { get; set; }

    /// <summary>Lọc theo trạng thái thẻ (Active, Suspended, Expired, Closed); rỗng là không lọc.</summary>
    public string MemberStatus { get; set; } = string.Empty;
}