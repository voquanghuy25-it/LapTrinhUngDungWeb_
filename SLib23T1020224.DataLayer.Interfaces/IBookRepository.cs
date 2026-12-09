using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.Interfaces;

/// <summary>
/// Repository xử lý dữ liệu đầu sách (<c>Books</c>) và các liên kết <c>BookAuthors</c>, <c>BookCategories</c>.
/// Không kế thừa ICommonRepository vì có các nghiệp vụ riêng (tìm kiếm, xóa mềm, gán tác giả/phân loại).
/// </summary>
public interface IBookRepository
{
    /// <summary>Lấy danh sách các lượt mượn gần nhất của đầu sách.</summary>
    Task<List<BookLoanHistoryDTO>> ListRecentLoansAsync(int bookId, int top = 10);

    /// <summary>Tìm kiếm, lọc, phân trang các đầu sách đang sử dụng (IsActive = 1).</summary>
    Task<PagedResult<BookDTO>> ListAsync(BookSearchInput input);

    /// <summary>Lấy một đầu sách (kể cả đã ngừng sử dụng) kèm tên NXB, ngôn ngữ, tác giả, phân loại; null nếu không có.</summary>
    Task<BookDTO?> GetAsync(int id);

    /// <summary>Bổ sung đầu sách mới, trả về mã vừa sinh.</summary>
    Task<int> AddAsync(Book data);

    /// <summary>Cập nhật thông tin đầu sách (không đổi IsActive, CreatedAt).</summary>
    Task<bool> UpdateAsync(Book data);

    /// <summary>Xóa mềm: đặt IsActive = 0.</summary>
    Task<bool> SoftDeleteAsync(int id);

    /// <summary>Kiểm tra đầu sách có bản sao nào đang được mượn hay không.</summary>
    Task<bool> HasCopyOnLoanAsync(int id);

    /// <summary>Danh sách tác giả của sách, theo thứ tự tác giả.</summary>
    Task<IEnumerable<Author>> ListAuthorsAsync(int bookId);

    /// <summary>Danh sách phân loại đã gán cho sách.</summary>
    Task<IEnumerable<Category>> ListCategoriesAsync(int bookId);

    /// <summary>
    /// Ghi lại danh sách tác giả của sách theo đúng thứ tự truyền vào:
    /// gỡ tác giả không còn trong danh sách, thêm tác giả mới, cập nhật thứ tự (giữ nguyên Contribution cũ).
    /// </summary>
    Task SaveAuthorsAsync(int bookId, IReadOnlyList<int> authorIds);

    /// <summary>Ghi lại danh sách phân loại của sách: gỡ phân loại không còn trong danh sách và thêm phân loại mới.</summary>
    Task SaveCategoriesAsync(int bookId, IReadOnlyList<int> categoryIds);

    /// <summary>Tìm đầu sách theo mã ISBN (loại trừ ignoreBookId khi cập nhật).</summary>
    Task<Book?> GetByIsbnAsync(string isbn, int ignoreBookId = 0);
}