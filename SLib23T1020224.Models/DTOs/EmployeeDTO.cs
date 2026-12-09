using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.Models.DTOs;

/// <summary>
/// Thông tin nhân viên dùng để hiển thị. Không chứa mật khẩu (Password luôn là null).
/// </summary>
public class EmployeeDTO : Employee
{
}

/// <summary>
/// Điều kiện tìm kiếm, lọc và phân trang danh sách nhân viên.
/// </summary>
public class EmployeeSearchInput
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;

    /// <summary>Họ tên hoặc email cần tìm (tìm tương đối); rỗng là không lọc.</summary>
    public string SearchValue { get; set; } = string.Empty;

    /// <summary>Lọc theo vai trò (admin, employee); rỗng là không lọc.</summary>
    public string Role { get; set; } = string.Empty;

    /// <summary>Lọc theo tình trạng: true = đang làm, false = đã nghỉ, null = tất cả.</summary>
    public bool? IsWorking { get; set; }
}