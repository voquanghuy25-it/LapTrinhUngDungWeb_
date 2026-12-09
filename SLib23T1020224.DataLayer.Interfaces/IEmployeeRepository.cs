using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.Interfaces;

/// <summary>
/// Repository xử lý dữ liệu nhân viên.
/// Không kế thừa ICommonRepository vì có các nghiệp vụ riêng (xác thực, đổi mật khẩu, tình trạng làm việc).
/// </summary>
public interface IEmployeeRepository
{
    /// <summary>Tìm kiếm, lọc và phân trang danh sách nhân viên (không bao gồm mật khẩu).</summary>
    Task<PagedResult<EmployeeDTO>> ListAsync(EmployeeSearchInput input);

    /// <summary>Lấy thông tin công khai của một nhân viên theo mã (không bao gồm mật khẩu).</summary>
    Task<EmployeeDTO?> GetAsync(int id);

    /// <summary>Lấy đầy đủ bản ghi (kể cả mật khẩu đã băm) theo email, phục vụ đăng nhập.</summary>
    Task<Employee?> GetByEmailAsync(string email);

    /// <summary>Lấy chuỗi mật khẩu đã băm của nhân viên (để kiểm tra mật khẩu cũ khi đổi mật khẩu).</summary>
    Task<string?> GetPasswordHashAsync(int employeeId);

    /// <summary>Kiểm tra email đã được nhân viên khác sử dụng hay chưa.</summary>
    Task<bool> ExistsEmailAsync(string email, int excludeEmployeeId = 0);

    /// <summary>Đếm số quản trị viên (admin) đang làm việc.</summary>
    Task<int> CountActiveAdminsAsync();

    /// <summary>Bổ sung nhân viên mới, ghi cả Password (đã băm), IsWorking, Role truyền vào. Trả về mã vừa sinh.</summary>
    Task<int> AddAsync(Employee data);

    /// <summary>Cập nhật hồ sơ nhân viên (không đổi Password, IsWorking, Role).</summary>
    Task<bool> UpdateAsync(Employee data);

    /// <summary>Cập nhật tình trạng làm việc (IsWorking).</summary>
    Task<bool> UpdateWorkingStatusAsync(int employeeId, bool isWorking);

    /// <summary>Cập nhật mật khẩu đã băm.</summary>
    Task<bool> UpdatePasswordAsync(int employeeId, string passwordHash);

    /// <summary>Cập nhật vai trò: "admin" hoặc "employee".</summary>
    Task<bool> UpdateRoleAsync(int employeeId, string role);

    /// <summary>Đếm số phiếu mượn do nhân viên này lập.</summary>
    Task<int> CountLoansAsync(int employeeId);

    /// <summary>Xóa hẳn nhân viên khỏi CSDL.</summary>
    Task<bool> DeleteAsync(int employeeId);
}