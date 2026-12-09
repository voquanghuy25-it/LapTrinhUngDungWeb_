using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.Models.DTOs;

public class BookCopyDTO : BookCopy
{
    public string? BookTitle { get; set; }
    public string? LocationCode { get; set; }
    public string? LocationName { get; set; }

    /// <summary>
    /// Cho biết bản sao đã từng có lịch sử mượn trả trong bảng <c>LoanItems</c> hay chưa.
    /// </summary>
    public bool HasLoanHistory { get; set; }
}