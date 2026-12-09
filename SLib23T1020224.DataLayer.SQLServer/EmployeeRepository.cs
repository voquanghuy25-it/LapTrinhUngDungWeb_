using Dapper;
using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.SQLServer;

/// <summary>
/// Cài đặt các phép xử lý dữ liệu trên bảng Employees (nhân viên) bằng Dapper.
/// </summary>
public class EmployeeRepository : IEmployeeRepository
{
    // Các cột công khai: KHÔNG gồm Password
    private const string PublicColumns =
        "EmployeeId, FirstName, LastName, DateOfBirth, Email, Phone, Address, IsWorking, Role, HireDate";

    private readonly DbHelper _db;

    public EmployeeRepository(DbHelper db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<PagedResult<EmployeeDTO>> ListAsync(EmployeeSearchInput input)
    {
        using var connection = _db.GetConnection();

        const string where = @"
                WHERE (@role = '' OR Role = @role)
                  AND (@isWorking IS NULL OR IsWorking = @isWorking)
                  AND (@pattern = ''
                       OR (LastName + ' ' + FirstName) LIKE @pattern ESCAPE '\'
                       OR Email LIKE @pattern ESCAPE '\')";

        string sql = @"
                SELECT COUNT(*) FROM Employees" + where + @";

                SELECT " + PublicColumns + @"
                FROM Employees" + where + @"
                ORDER BY LastName, FirstName, EmployeeId
                OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY;";

        var parameters = new
        {
            role = input.Role ?? string.Empty,
            isWorking = input.IsWorking,
            pattern = BuildLikePattern(input.SearchValue),
            offset = (input.Page - 1) * input.PageSize,
            pageSize = input.PageSize
        };

        using var multi = await connection.QueryMultipleAsync(sql, parameters);
        int total = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<EmployeeDTO>()).ToList();

        return new PagedResult<EmployeeDTO>
        {
            Items = items,
            TotalCount = total,
            Page = input.Page,
            PageSize = input.PageSize
        };
    }

    /// <inheritdoc />
    public async Task<EmployeeDTO?> GetAsync(int id)
    {
        using var connection = _db.GetConnection();
        string sql = "SELECT " + PublicColumns + " FROM Employees WHERE EmployeeId = @id";
        return await connection.QueryFirstOrDefaultAsync<EmployeeDTO>(sql, new { id });
    }

    /// <inheritdoc />
    public async Task<Employee?> GetByEmailAsync(string email)
    {
        using var connection = _db.GetConnection();
        const string sql = "SELECT TOP 1 * FROM Employees WHERE Email = @email";
        return await connection.QueryFirstOrDefaultAsync<Employee>(sql, new { email });
    }

    /// <inheritdoc />
    public async Task<string?> GetPasswordHashAsync(int employeeId)
    {
        using var connection = _db.GetConnection();
        const string sql = "SELECT Password FROM Employees WHERE EmployeeId = @employeeId";
        return await connection.ExecuteScalarAsync<string?>(sql, new { employeeId });
    }

    /// <inheritdoc />
    public async Task<bool> ExistsEmailAsync(string email, int excludeEmployeeId = 0)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                SELECT CAST(CASE WHEN
                    EXISTS (SELECT 1 FROM Employees WHERE Email = @email AND EmployeeId <> @excludeEmployeeId)
                THEN 1 ELSE 0 END AS bit)";
        return await connection.ExecuteScalarAsync<bool>(sql, new { email, excludeEmployeeId });
    }

    /// <inheritdoc />
    public async Task<int> CountActiveAdminsAsync()
    {
        using var connection = _db.GetConnection();
        const string sql = "SELECT COUNT(*) FROM Employees WHERE IsWorking = 1 AND Role = N'admin'";
        return await connection.ExecuteScalarAsync<int>(sql);
    }

    /// <inheritdoc />
    public async Task<int> AddAsync(Employee data)
    {
        using var connection = _db.GetConnection();
        const string sql = @"
                INSERT INTO Employees (FirstName, LastName, DateOfBirth, Email, Phone, Address,
                                       Password, IsWorking, Role, HireDate)
                VALUES (@FirstName, @LastName, @DateOfBirth, @Email, @Phone, @Address,
                        @Password, @IsWorking, @Role, @HireDate);
                SELECT CAST(SCOPE_IDENTITY() AS int);";
        return await connection.ExecuteScalarAsync<int>(sql, data);
    }

    /// <inheritdoc />
    public async Task<bool> UpdateAsync(Employee data)
    {
        using var connection = _db.GetConnection();
        // Cố ý KHÔNG cập nhật Password, IsWorking, Role (mỗi thứ có thao tác riêng)
        const string sql = @"
                UPDATE Employees
                SET FirstName = @FirstName,
                    LastName = @LastName,
                    DateOfBirth = @DateOfBirth,
                    Email = @Email,
                    Phone = @Phone,
                    Address = @Address,
                    HireDate = @HireDate
                WHERE EmployeeId = @EmployeeId";
        return await connection.ExecuteAsync(sql, data) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> UpdateWorkingStatusAsync(int employeeId, bool isWorking)
    {
        using var connection = _db.GetConnection();
        const string sql = "UPDATE Employees SET IsWorking = @isWorking WHERE EmployeeId = @employeeId";
        return await connection.ExecuteAsync(sql, new { employeeId, isWorking }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> UpdatePasswordAsync(int employeeId, string passwordHash)
    {
        using var connection = _db.GetConnection();
        const string sql = "UPDATE Employees SET Password = @passwordHash WHERE EmployeeId = @employeeId";
        return await connection.ExecuteAsync(sql, new { employeeId, passwordHash }) > 0;
    }

    /// <inheritdoc />
    public async Task<bool> UpdateRoleAsync(int employeeId, string role)
    {
        using var connection = _db.GetConnection();
        const string sql = "UPDATE Employees SET Role = @role WHERE EmployeeId = @employeeId";
        return await connection.ExecuteAsync(sql, new { employeeId, role }) > 0;
    }
    /// <inheritdoc />
    public async Task<int> CountLoansAsync(int employeeId)
    {
        using var connection = _db.GetConnection();
        const string sql = "SELECT COUNT(*) FROM Loans WHERE EmployeeId = @employeeId";
        return await connection.ExecuteScalarAsync<int>(sql, new { employeeId });
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(int employeeId)
    {
        using var connection = _db.GetConnection();
        const string sql = "DELETE FROM Employees WHERE EmployeeId = @employeeId";
        return await connection.ExecuteAsync(sql, new { employeeId }) > 0;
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