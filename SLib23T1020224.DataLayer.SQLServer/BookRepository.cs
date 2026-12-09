using Dapper;
using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.Constants;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.SQLServer;

/// <summary>
/// Cài đặt các phép xử lý dữ liệu trên bảng Books (đầu sách) bằng Dapper.
/// </summary>
public class BookRepository : IBookRepository
{
    private readonly DbHelper _db;

    public BookRepository(DbHelper db)
    {
        _db = db;
    }

    // [NGHIỆP VỤ: LẤY THÔNG TIN ĐẦU SÁCH KÈM TỒN KHO & DANH MỤC LIÊN QUAN]
    // Câu SELECT dùng chung để ghép thêm:
    // - Tên NXB (Publishers), Tên ngôn ngữ (Languages)
    // - Chuỗi tên nhiều tác giả / nhiều phân loại gom thành 1 dòng bằng STUFF + FOR XML PATH
    // - TotalCopies: Tổng số bản sao vật lý của đầu sách
    // - AvailableCopies: Số bản sao đang ở trạng thái 'Available' (sẵn sàng cho mượn)
    private const string DtoSelect = @"
                SELECT b.*,
                       p.PublisherName,
                       l.LanguageName,
                       ISNULL(STUFF((SELECT N', ' + a.AuthorName
                                     FROM BookAuthors ba JOIN Authors a ON a.AuthorId = ba.AuthorId
                                     WHERE ba.BookId = b.BookId
                                     ORDER BY ba.AuthorOrder, a.AuthorName
                                     FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N''), N'') AS Authors,
                       ISNULL(STUFF((SELECT N', ' + c.CategoryName
                                     FROM BookCategories bc JOIN Categories c ON c.CategoryId = bc.CategoryId
                                     WHERE bc.BookId = b.BookId
                                     ORDER BY c.CategoryName
                                     FOR XML PATH(''), TYPE).value('.', 'NVARCHAR(MAX)'), 1, 2, N''), N'') AS Categories,
                       (SELECT COUNT(*) FROM BookCopies cp WHERE cp.BookId = b.BookId) AS TotalCopies,
                       (SELECT COUNT(*) FROM BookCopies cp WHERE cp.BookId = b.BookId AND cp.CopyStatus = 'Available') AS AvailableCopies
                FROM Books b
                     LEFT JOIN Publishers p ON p.PublisherId = b.PublisherId
                     LEFT JOIN Languages l ON l.LanguageId = b.LanguageId";

    // [NGHIỆP VỤ: TÌM KIẾM, LỌC ĐA ĐIỀU KIỆN & PHÂN TRANG DANH SÁCH ĐẦU SÁCH]
    public async Task<PagedResult<BookDTO>> ListAsync(BookSearchInput input)
    {
        using var connection = _db.GetConnection();

        // Điều kiện lọc tổng hợp:
        // 1. Chỉ lấy đầu sách đang lưu hành (b.IsActive = 1)
        // 2. Lọc theo NXB, Ngôn ngữ, Phân loại (nếu tham số > 0)
        // 3. Lọc theo tình trạng tồn kho (@stockStatus):
        //    - 'available': Có ít nhất 1 bản sao sẵn sàng cho mượn
        //    - 'out_of_stock': Có bản sao trong kho nhưng tất cả đều đang mượn/mất/rút kho (Available = 0)
        //    - 'no_copies': Chưa nhập bất kỳ bản sao nào (Total = 0)
        // 4. Tìm kiếm từ khóa gần đúng (LIKE) trên Tên sách, Phụ đề, Mã ISBN hoặc Tên tác giả
        const string where = @"
                WHERE b.IsActive = 1
                  AND (@publisherId = 0 OR b.PublisherId = @publisherId)
                  AND (@languageId = 0 OR b.LanguageId = @languageId)
                  AND (@categoryId = 0 OR EXISTS (SELECT 1 FROM BookCategories bc
                                                  WHERE bc.BookId = b.BookId AND bc.CategoryId = @categoryId))
                  AND (@stockStatus = ''
                       OR (@stockStatus = 'available' AND EXISTS (SELECT 1 FROM BookCopies cp WHERE cp.BookId = b.BookId AND cp.CopyStatus = 'Available'))
                       OR (@stockStatus = 'out_of_stock' AND EXISTS (SELECT 1 FROM BookCopies cp WHERE cp.BookId = b.BookId)
                                                         AND NOT EXISTS (SELECT 1 FROM BookCopies cp WHERE cp.BookId = b.BookId AND cp.CopyStatus = 'Available'))
                       OR (@stockStatus = 'no_copies' AND NOT EXISTS (SELECT 1 FROM BookCopies cp WHERE cp.BookId = b.BookId)))
                  AND (@pattern = ''
                       OR b.Title LIKE @pattern ESCAPE '\'
                       OR b.Subtitle LIKE @pattern ESCAPE '\'
                       OR b.ISBN LIKE @pattern ESCAPE '\'
                       OR EXISTS (SELECT 1 FROM BookAuthors ba JOIN Authors a ON a.AuthorId = ba.AuthorId
                                  WHERE ba.BookId = b.BookId AND a.AuthorName LIKE @pattern ESCAPE '\'))";

        // Chạy 2 câu truy vấn cùng lúc: đếm tổng số bản ghi khớp điều kiện + lấy dữ liệu của trang hiện tại
        string sql = @"
                SELECT COUNT(*) FROM Books b" + where + @";
                " + DtoSelect + where + @"
                ORDER BY b.Title, b.BookId
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

        var parameters = new
        {
            publisherId = input.PublisherId,
            languageId = input.LanguageId,
            categoryId = input.CategoryId,
            stockStatus = input.StockStatus,
            pattern = BuildLikePattern(input.SearchValue),
            offset = (input.Page - 1) * input.PageSize,
            pageSize = input.PageSize
        };

        using var multi = await connection.QueryMultipleAsync(sql, parameters);
        int total = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<BookDTO>()).ToList();

        return new PagedResult<BookDTO>
        {
            Items = items,
            TotalCount = total,
            Page = input.Page,
            PageSize = input.PageSize
        };
    }

    // [NGHIỆP VỤ: LẤY CHI TIẾT 1 ĐẦU SÁCH THEO ID]
    public async Task<BookDTO?> GetAsync(int id)
    {
        using var connection = _db.GetConnection();
        string sql = DtoSelect + " WHERE b.BookId = @id";
        return await connection.QueryFirstOrDefaultAsync<BookDTO>(sql, new { id });
    }

    // [NGHIỆP VỤ: THÊM MỚI ĐẦU SÁCH VÀ TRẢ VỀ BOOKID VỪA TẠO]
    public async Task<int> AddAsync(Book data)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                INSERT INTO Books (ISBN, Title, Subtitle, PublisherId, LanguageId, PublicationYear,
                                   Edition, Description, PageCount, CoverImagePath, IsActive, CreatedAt)
                VALUES (@ISBN, @Title, @Subtitle, @PublisherId, @LanguageId, @PublicationYear,
                        @Edition, @Description, @PageCount, @CoverImagePath, @IsActive, @CreatedAt);
                SELECT CAST(SCOPE_IDENTITY() AS int);";
        return await connection.ExecuteScalarAsync<int>(sql, data);
    }

    // [NGHIỆP VỤ: CẬP NHẬT THÔNG TIN ĐẦU SÁCH]
    // Không cập nhật IsActive và CreatedAt để bảo toàn lịch sử tạo và trạng thái lưu hành
    public async Task<bool> UpdateAsync(Book data)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                UPDATE Books
                SET ISBN = @ISBN,
                    Title = @Title,
                    Subtitle = @Subtitle,
                    PublisherId = @PublisherId,
                    LanguageId = @LanguageId,
                    PublicationYear = @PublicationYear,
                    Edition = @Edition,
                    Description = @Description,
                    PageCount = @PageCount,
                    CoverImagePath = @CoverImagePath,
                    UpdatedAt = GETDATE()
                WHERE BookId = @BookId";
        return await connection.ExecuteAsync(sql, data) > 0;
    }

    // [NGHIỆP VỤ: XÓA MỀM ĐẦU SÁCH (CHUYỂN SANG NGỪNG LƯU HÀNH)]
    // Không dùng DELETE vật lý để tránh mất lịch sử mượn trả cũ
    public async Task<bool> SoftDeleteAsync(int id)
    {
        using var connection = _db.GetConnection();
        const string sql = "UPDATE Books SET IsActive = 0, UpdatedAt = GETDATE() WHERE BookId = @id";
        return await connection.ExecuteAsync(sql, new { id }) > 0;
    }

    // [NGHIỆP VỤ: KIỂM TRA ĐẦU SÁCH CÓ BẢN SAO NÀO ĐANG ĐƯỢC MƯỢN KHÔNG]
    // Dùng để chặn thao tác xóa đầu sách nếu còn cuốn đang nằm trong tay độc giả
    public async Task<bool> HasCopyOnLoanAsync(int id)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                SELECT CAST(CASE WHEN
                    EXISTS (SELECT 1 FROM BookCopies WHERE BookId = @id AND CopyStatus = @status)
                THEN 1 ELSE 0 END AS bit)";
        return await connection.ExecuteScalarAsync<bool>(sql,
            new { id, status = DatabaseConstants.BOOKCOPIES_COPYSTATUS_ONLOAN });
    }

    // [NGHIỆP VỤ: LẤY DANH SÁCH TÁC GIẢ ĐÃ GÁN CHO ĐẦU SÁCH]
    public async Task<IEnumerable<Author>> ListAuthorsAsync(int bookId)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                SELECT a.*
                FROM BookAuthors ba JOIN Authors a ON a.AuthorId = ba.AuthorId
                WHERE ba.BookId = @bookId
                ORDER BY ba.AuthorOrder, a.AuthorName";
        return await connection.QueryAsync<Author>(sql, new { bookId });
    }

    // [NGHIỆP VỤ: LẤY DANH SÁCH PHÂN LOẠI ĐÃ GÁN CHO ĐẦU SÁCH]
    public async Task<IEnumerable<Category>> ListCategoriesAsync(int bookId)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                SELECT c.*
                FROM BookCategories bc JOIN Categories c ON c.CategoryId = bc.CategoryId
                WHERE bc.BookId = @bookId
                ORDER BY c.CategoryName";
        return await connection.QueryAsync<Category>(sql, new { bookId });
    }

    // [NGHIỆP VỤ: ĐỒNG BỘ DANH SÁCH TÁC GIẢ CỦA ĐẦU SÁCH TRONG 1 TRANSACTION]
    // Xóa các tác giả bị gỡ ra, đồng thời cập nhật lại thứ tự tác giả (AuthorOrder)
    public async Task SaveAuthorsAsync(int bookId, IReadOnlyList<int> authorIds)
    {
        using var connection = _db.GetConnection();
        await connection.OpenAsync();
        using var tran = connection.BeginTransaction();

        if (authorIds.Count == 0)
        {
            await connection.ExecuteAsync("DELETE FROM BookAuthors WHERE BookId = @bookId",
                new { bookId }, tran);
        }
        else
        {
            await connection.ExecuteAsync(
                "DELETE FROM BookAuthors WHERE BookId = @bookId AND AuthorId NOT IN @authorIds",
                new { bookId, authorIds }, tran);
        }

        const string upsert = @"
                UPDATE BookAuthors SET AuthorOrder = @authorOrder
                WHERE BookId = @bookId AND AuthorId = @authorId;
                IF @@ROWCOUNT = 0
                    INSERT INTO BookAuthors (BookId, AuthorId, AuthorOrder)
                    VALUES (@bookId, @authorId, @authorOrder);";
        for (int i = 0; i < authorIds.Count; i++)
        {
            await connection.ExecuteAsync(upsert,
                new { bookId, authorId = authorIds[i], authorOrder = (short)(i + 1) }, tran);
        }

        tran.Commit();
    }

    // [NGHIỆP VỤ: ĐỒNG BỘ DANH SÁCH PHÂN LOẠI CỦA ĐẦU SÁCH TRONG 1 TRANSACTION]
    public async Task SaveCategoriesAsync(int bookId, IReadOnlyList<int> categoryIds)
    {
        using var connection = _db.GetConnection();
        await connection.OpenAsync();
        using var tran = connection.BeginTransaction();

        if (categoryIds.Count == 0)
        {
            await connection.ExecuteAsync("DELETE FROM BookCategories WHERE BookId = @bookId",
                new { bookId }, tran);
        }
        else
        {
            await connection.ExecuteAsync(
                "DELETE FROM BookCategories WHERE BookId = @bookId AND CategoryId NOT IN @categoryIds",
                new { bookId, categoryIds }, tran);
        }

        const string insert = @"
                IF NOT EXISTS (SELECT 1 FROM BookCategories WHERE BookId = @bookId AND CategoryId = @categoryId)
                    INSERT INTO BookCategories (BookId, CategoryId) VALUES (@bookId, @categoryId);";
        foreach (int categoryId in categoryIds)
        {
            await connection.ExecuteAsync(insert, new { bookId, categoryId }, tran);
        }

        tran.Commit();
    }

    // [NGHIỆP VỤ: TÌM ĐẦU SÁCH TRÙNG MÃ ISBN]
    // Dùng để báo lỗi tiếng Việt rõ ràng thay vì để SQL Server ném lỗi Unique Index
    public async Task<Book?> GetByIsbnAsync(string isbn, int ignoreBookId = 0)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
            SELECT TOP 1 *
            FROM Books
            WHERE ISBN = @isbn AND BookId <> @ignoreBookId;";
        return await connection.QueryFirstOrDefaultAsync<Book>(sql, new { isbn, ignoreBookId });
    }

    // [NGHIỆP VỤ: LẤY TOP 10 LƯỢT MƯỢN GẦN NHẤT CỦA ĐẦU SÁCH]
    // Kết nối 4 bảng LoanItems - Loans - BookCopies - Members để hiển thị ở trang Chi tiết đầu sách
    public async Task<List<BookLoanHistoryDTO>> ListRecentLoansAsync(int bookId, int top = 10)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                SELECT TOP (@top)
                       l.LoanId,
                       l.LoanCode,
                       bc.BookCopyId,
                       bc.Barcode,
                       m.MemberId,
                       m.MemberCode,
                       m.FullName AS MemberFullName,
                       l.BorrowedAt,
                       li.DueAt,
                       li.ReturnedAt,
                       li.ItemStatus,
                       li.ReturnCondition
                FROM LoanItems li
                     JOIN Loans l ON l.LoanId = li.LoanId
                     JOIN BookCopies bc ON bc.BookCopyId = li.BookCopyId
                     JOIN Members m ON m.MemberId = l.MemberId
                WHERE bc.BookId = @bookId
                ORDER BY l.BorrowedAt DESC, li.LoanItemId DESC;";
        var list = await connection.QueryAsync<BookLoanHistoryDTO>(sql, new { bookId, top });
        return list.ToList();
    }

    // [HÀM HỖ TRỢ: CHỐNG LỖI KÝ TỰ ĐẶC BIỆT SQL LIKE]
    // Escape các ký tự %, _, [, \ trước khi đưa vào mệnh đề LIKE
    private static string BuildLikePattern(string? searchValue)
    {
        if (string.IsNullOrWhiteSpace(searchValue))
            return string.Empty;

        string escaped = searchValue.Trim()
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_")
            .Replace("[", "\\[");
        return "%" + escaped + "%";
    }
}