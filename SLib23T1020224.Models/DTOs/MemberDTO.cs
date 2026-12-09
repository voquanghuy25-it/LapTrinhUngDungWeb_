using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.Models.DTOs;

/// <summary>
/// Thông tin độc giả dùng để hiển thị: gồm đầy đủ thông tin của <see cref="Member"/>
/// và bổ sung tên loại độc giả (phân loại).
/// </summary>
public class MemberDTO : Member
{
    /// <summary>
    /// Tên loại độc giả (lấy từ bảng <c>MemberTypes</c>).
    /// </summary>
    public string MemberTypeName { get; set; } = string.Empty;
}