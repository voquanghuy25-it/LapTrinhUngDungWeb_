using Dapper;
using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.Constants;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.SQLServer;

public class BookCopyRepository : IBookCopyRepository
{
    private readonly DbHelper _db;

    public BookCopyRepository(DbHelper db)
    {
        _db = db;
    }

    // [NGHIỆP VỤ: LẤY DANH SÁCH BẢN SAO CỦA 1 ĐẦU SÁCH]
    // Kèm tên vị trí kệ (Locations) và cờ HasLoanHistory (kiểm tra đã từng nằm trong LoanItems chưa)
    public async Task<List<BookCopyDTO>> ListByBookIdAsync(int bookId)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
            SELECT bc.*,
                   b.Title AS BookTitle,
                   l.LocationCode,
                   l.LocationName,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM LoanItems li WHERE li.BookCopyId = bc.BookCopyId)
                             THEN 1 ELSE 0 END AS bit) AS HasLoanHistory
            FROM BookCopies bc
                 JOIN Books b ON b.BookId = bc.BookId
                 LEFT JOIN Locations l ON l.LocationId = bc.LocationId
            WHERE bc.BookId = @bookId
            ORDER BY bc.BookCopyId ASC;";
        var list = await connection.QueryAsync<BookCopyDTO>(sql, new { bookId });
        return list.ToList();
    }

    // [NGHIỆP VỤ: LẤY THÔNG TIN CHI TIẾT 1 BẢN SAO THEO ID]
    public async Task<BookCopyDTO?> GetAsync(int bookCopyId)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
            SELECT bc.*,
                   b.Title AS BookTitle,
                   l.LocationCode,
                   l.LocationName,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM LoanItems li WHERE li.BookCopyId = bc.BookCopyId)
                             THEN 1 ELSE 0 END AS bit) AS HasLoanHistory
            FROM BookCopies bc
                 JOIN Books b ON b.BookId = bc.BookId
                 LEFT JOIN Locations l ON l.LocationId = bc.LocationId
            WHERE bc.BookCopyId = @bookCopyId;";
        return await connection.QueryFirstOrDefaultAsync<BookCopyDTO>(sql, new { bookCopyId });
    }

    // [NGHIỆP VỤ: KIỂM TRA TRÙNG MÃ VẠCH BARCODE TOÀN HỆ THỐNG]
    public async Task<bool> IsBarcodeExistsAsync(string barcode, int ignoreBookCopyId = 0)
    {
        using var connection = _db.GetConnection();
        const string sql = "SELECT COUNT(*) FROM BookCopies WHERE Barcode = @barcode AND BookCopyId <> @ignoreBookCopyId;";
        return await connection.ExecuteScalarAsync<int>(sql, new { barcode, ignoreBookCopyId }) > 0;
    }

    // [NGHIỆP VỤ: KIỂM TRA BẢN SAO ĐÃ TỪNG CÓ LỊCH SỬ MƯỢN TRẢ CHƯA]
    // Nếu đã có trong bảng LoanItems thì cấm xóa vật lý để tránh lỗi khóa ngoại FK_LoanItems_BookCopies
    public async Task<bool> HasLoanHistoryAsync(int bookCopyId)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
            SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM LoanItems WHERE BookCopyId = @bookCopyId)
                             THEN 1 ELSE 0 END AS bit);";
        return await connection.ExecuteScalarAsync<bool>(sql, new { bookCopyId });
    }

    // [NGHIỆP VỤ: TÌM SỐ THỨ TỰ LỚN NHẤT CỦA DÃY MÃ VẠCH TỰ SINH (BCxxxxxx)]
    // Ví dụ trong DB đang có đến BC000007 -> hàm trả về 7 để lần thêm tiếp theo bắt đầu từ BC000008
    public async Task<int> GetMaxAutoBarcodeNumberAsync()
    {
        using var connection = _db.GetConnection();
        const string sql = @"
            SELECT Barcode
            FROM BookCopies
            WHERE Barcode LIKE 'BC[0-9]%'
              AND LEN(Barcode) > 2
              AND SUBSTRING(Barcode, 3, LEN(Barcode) - 2) NOT LIKE '%[^0-9]%';";
        var barcodes = await connection.QueryAsync<string>(sql);
        int maxNumber = 0;
        foreach (var code in barcodes)
        {
            if (int.TryParse(code.AsSpan(2), out int num) && num > maxNumber)
                maxNumber = num;
        }
        return maxNumber;
    }

    // [NGHIỆP VỤ: THÊM MỚI 1 BẢN SAO]
    public async Task<int> AddAsync(BookCopy data)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
            INSERT INTO BookCopies (BookId, Barcode, LocationId, AcquisitionDate, AcquisitionPrice, CopyCondition, CopyStatus, Notes)
            VALUES (@BookId, @Barcode, @LocationId, @AcquisitionDate, @AcquisitionPrice, @CopyCondition, @CopyStatus, @Notes);
            SELECT CAST(SCOPE_IDENTITY() AS int);";
        return await connection.ExecuteScalarAsync<int>(sql, data);
    }

    // [NGHIỆP VỤ: THÊM HÀNG LOẠT NHIỀU BẢN SAO TRONG 1 TRANSACTION]
    // Đảm bảo nếu 1 cuốn lỗi thì toàn bộ lô nhập được Rollback, không sinh dữ liệu dở dang
    public async Task AddBatchAsync(IEnumerable<BookCopy> copies)
    {
        using var connection = _db.GetConnection();
        await connection.OpenAsync();
        using var tran = connection.BeginTransaction();
        try
        {
            const string sql = @"
                INSERT INTO BookCopies (BookId, Barcode, LocationId, AcquisitionDate, AcquisitionPrice, CopyCondition, CopyStatus, Notes)
                VALUES (@BookId, @Barcode, @LocationId, @AcquisitionDate, @AcquisitionPrice, @CopyCondition, @CopyStatus, @Notes);";
            foreach (var item in copies)
            {
                await connection.ExecuteAsync(sql, item, tran);
            }
            tran.Commit();
        }
        catch
        {
            tran.Rollback();
            throw;
        }
    }

    // [NGHIỆP VỤ: CẬP NHẬT THÔNG TIN / TRẠNG THÁI BẢN SAO]
    public async Task<bool> UpdateAsync(BookCopy data)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
            UPDATE BookCopies
            SET Barcode = @Barcode,
                LocationId = @LocationId,
                AcquisitionDate = @AcquisitionDate,
                AcquisitionPrice = @AcquisitionPrice,
                CopyCondition = @CopyCondition,
                CopyStatus = @CopyStatus,
                Notes = @Notes
            WHERE BookCopyId = @BookCopyId;";
        return await connection.ExecuteAsync(sql, data) > 0;
    }

    // [NGHIỆP VỤ: XÓA VẬT LÝ BẢN SAO AN TOÀN Ở TẦNG SQL]
    // Chỉ cho phép DELETE khi không ở trạng thái OnLoan và chưa từng xuất hiện trong LoanItems
    public async Task<bool> DeleteAsync(int bookCopyId)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
            DELETE FROM BookCopies
            WHERE BookCopyId = @bookCopyId
              AND CopyStatus <> @onLoanStatus
              AND NOT EXISTS (SELECT 1 FROM LoanItems WHERE BookCopyId = @bookCopyId);";
        return await connection.ExecuteAsync(sql, new
        {
            bookCopyId,
            onLoanStatus = DatabaseConstants.BOOKCOPIES_COPYSTATUS_ONLOAN
        }) > 0;
    }

    // [NGHIỆP VỤ: LẤY DANH SÁCH VỊ TRÍ KỆ ĐANG HOẠT ĐỘNG]
    public async Task<List<Location>> GetLocationsAsync()
    {
        using var connection = _db.GetConnection();
        const string sql = "SELECT * FROM Locations WHERE IsActive = 1 ORDER BY LocationName;";
        var list = await connection.QueryAsync<Location>(sql);
        return list.ToList();
    }
}