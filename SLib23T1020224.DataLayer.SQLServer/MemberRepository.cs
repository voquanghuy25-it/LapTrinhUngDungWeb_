using Dapper;
using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.SQLServer;

/// <summary>
/// Cài đặt các phép xử lý dữ liệu trên bảng <c>Members</c> (độc giả) bằng Dapper.
/// </summary>
public class MemberRepository : IMemberRepository
{
    private readonly DbHelper _db;

    public MemberRepository(DbHelper db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<PagedResult<MemberDTO>> ListAsync(MemberSearchInput input)
    {
        using var connection = _db.GetConnection();

        const string where = @"
                WHERE (@memberTypeId = 0 OR m.MemberTypeId = @memberTypeId)
                  AND (@memberStatus = '' OR m.MemberStatus = @memberStatus)
                  AND (@pattern = '' OR m.FullName LIKE @pattern ESCAPE '\')";

        string sql = @"
                SELECT COUNT(*) FROM Members m" + where + @";

                SELECT m.*, t.TypeName AS MemberTypeName
                FROM Members m
                     JOIN MemberTypes t ON t.MemberTypeId = m.MemberTypeId" + where + @"
                ORDER BY m.MemberCode
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

        var parameters = new
        {
            memberTypeId = input.MemberTypeId,
            memberStatus = input.MemberStatus ?? string.Empty,
            pattern = BuildLikePattern(input.SearchValue),
            offset = (input.Page - 1) * input.PageSize,
            pageSize = input.PageSize
        };

        using var multi = await connection.QueryMultipleAsync(sql, parameters);
        int total = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<MemberDTO>()).ToList();

        return new PagedResult<MemberDTO>
        {
            Items = items,
            TotalCount = total,
            Page = input.Page,
            PageSize = input.PageSize
        };
    }

    /// <inheritdoc />
    public async Task<MemberDTO?> GetAsync(int id)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                SELECT m.*, t.TypeName AS MemberTypeName
                FROM Members m
                     JOIN MemberTypes t ON t.MemberTypeId = m.MemberTypeId
                WHERE m.MemberId = @id";
        return await connection.QueryFirstOrDefaultAsync<MemberDTO>(sql, new { id });
    }

    /// <inheritdoc />
    public async Task<int> AddAsync(Member data)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                INSERT INTO Members (MemberCode, MemberTypeId, FullName, DateOfBirth, Gender, Email, Phone,
                                     Address, Organization, RegisteredAt, ExpiredAt, MemberStatus, Notes)
                VALUES (@MemberCode, @MemberTypeId, @FullName, @DateOfBirth, @Gender, @Email, @Phone,
                        @Address, @Organization, @RegisteredAt, @ExpiredAt, @MemberStatus, @Notes);
                SELECT CAST(SCOPE_IDENTITY() AS int);";
        return await connection.ExecuteScalarAsync<int>(sql, data);
    }

    /// <inheritdoc />
    public async Task<bool> UpdateAsync(Member data)
    {
        using var connection = _db.GetConnection();
        // Cố ý KHÔNG cập nhật RegisteredAt, ExpiredAt, MemberStatus:
        // các cột này chỉ được thay đổi qua gia hạn thẻ hoặc khóa/mở khóa.
        const string sql = @"
                UPDATE Members
                SET MemberCode = @MemberCode,
                    MemberTypeId = @MemberTypeId,
                    FullName = @FullName,
                    DateOfBirth = @DateOfBirth,
                    Gender = @Gender,
                    Email = @Email,
                    Phone = @Phone,
                    Address = @Address,
                    Organization = @Organization,
                    Notes = @Notes
                WHERE MemberId = @MemberId";
        return await connection.ExecuteAsync(sql, data) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> UpdateStatusAsync(int id, string memberStatus)
    {
        using var connection = _db.GetConnection();
        const string sql = "UPDATE Members SET MemberStatus = @memberStatus WHERE MemberId = @id";
        return await connection.ExecuteAsync(sql, new { id, memberStatus }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> RenewAsync(int id, DateTime expiredAt, string memberStatus)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                UPDATE Members
                SET ExpiredAt = @expiredAt,
                    MemberStatus = @memberStatus
                WHERE MemberId = @id";
        return await connection.ExecuteAsync(sql, new { id, expiredAt, memberStatus }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(int id)
    {
        using var connection = _db.GetConnection();
        const string sql = "DELETE FROM Members WHERE MemberId = @id";
        return await connection.ExecuteAsync(sql, new { id }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> InUseAsync(int id)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                SELECT CAST(CASE WHEN
                    EXISTS (SELECT 1 FROM Loans WHERE MemberId = @id)
                THEN 1 ELSE 0 END AS bit)";
        return await connection.ExecuteScalarAsync<bool>(sql, new { id });
    }

    /// <inheritdoc />
    public async Task<bool> CodeExistsAsync(string memberCode, int excludeId)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                SELECT CAST(CASE WHEN
                    EXISTS (SELECT 1 FROM Members WHERE MemberCode = @memberCode AND MemberId <> @excludeId)
                THEN 1 ELSE 0 END AS bit)";
        return await connection.ExecuteScalarAsync<bool>(sql, new { memberCode, excludeId });
    }

    /// <summary>
    /// Tạo mẫu tìm kiếm tương đối cho LIKE: %giá trị%. Các ký tự đặc biệt (\ % _ [) được escape.
    /// </summary>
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