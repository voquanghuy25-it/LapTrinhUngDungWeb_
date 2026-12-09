namespace SLib23T1020224.Models.DTOs;

/// <summary>
/// Thông tin một lượt mượn của đầu sách (hiển thị trong trang chi tiết đầu sách).
/// </summary>
public class BookLoanHistoryDTO
{
    public int LoanId { get; set; }
    public string LoanCode { get; set; } = string.Empty;
    public int BookCopyId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public int MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberFullName { get; set; } = string.Empty;
    public DateTime BorrowedAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public string ItemStatus { get; set; } = string.Empty;
    public string? ReturnCondition { get; set; }
}