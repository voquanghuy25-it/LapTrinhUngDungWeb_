using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.Models.DTOs;

/// <summary>
/// Thông tin đầu sách dùng để hiển thị: gồm đầy đủ thông tin của <see cref="Book"/>
/// và bổ sung tên nhà xuất bản, tên ngôn ngữ, danh sách tác giả, danh sách phân loại, thống kê bản sao.
/// </summary>
public class BookDTO : Book
{
    /// <summary>Tên nhà xuất bản (lấy từ bảng <c>Publishers</c>).</summary>
    public string? PublisherName { get; set; }

    /// <summary>Tên ngôn ngữ (lấy từ bảng <c>Languages</c>).</summary>
    public string? LanguageName { get; set; }

    /// <summary>Tên các tác giả, phân cách bởi dấu phẩy (theo thứ tự tác giả).</summary>
    public string Authors { get; set; } = string.Empty;

    /// <summary>Tên các phân loại, phân cách bởi dấu phẩy.</summary>
    public string Categories { get; set; } = string.Empty;

    /// <summary>Tổng số bản sao (<c>BookCopies</c>) của đầu sách.</summary>
    public int TotalCopies { get; set; }

    /// <summary>Số bản sao đang sẵn sàng cho mượn (<c>CopyStatus = 'Available'</c>).</summary>
    public int AvailableCopies { get; set; }
}