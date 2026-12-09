using System.Security.Cryptography;
using System.Text;
using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.BusinessLayer;

/// <summary>
/// Cung cấp các chức năng nghiệp vụ liên quan đến nhân viên (<see cref="Employee"/>).
/// Quy ước chung: khi dữ liệu hoặc thao tác không hợp lệ thì ném <see cref="Exception"/> kèm thông báo lỗi.
/// Quy tắc mật khẩu: quản trị viên chỉ đặt mật khẩu ban đầu khi tạo tài khoản; sau đó chỉ chính chủ tài khoản
/// mới đổi được (phải nhập mật khẩu hiện tại). Không có chức năng nào cho phép admin đổi mật khẩu của người khác.
/// </summary>
public class EmployeeService
{
    private const int MaxPageSize = 100;
    private const int FirstNameMaxLength = 50;
    private const int LastNameMaxLength = 100;
    private const int EmailMaxLength = 50;
    private const int PhoneMaxLength = 20;
    private const int AddressMaxLength = 255;
    private const int MinPasswordLength = 6;
    private const int MaxPasswordLength = 100;

    private const string RoleAdmin = "admin";
    private const string RoleEmployee = "employee";
    private static readonly string[] ValidRoles = { RoleAdmin, RoleEmployee };

    private readonly IEmployeeRepository _repository;

    public EmployeeService(IEmployeeRepository repository)
    {
        _repository = repository
            ?? throw new Exception("Không có đối tượng xử lý dữ liệu nhân viên.");
    }

    // ===== Xác thực đăng nhập =====

    /// <summary>
    /// Kiểm tra email và mật khẩu đăng nhập.
    /// </summary>
    /// <returns>Nhân viên nếu hợp lệ; null nếu sai thông tin, đã nghỉ việc hoặc chưa có mật khẩu.</returns>
    public async Task<Employee?> AuthenticateAsync(string? email, string? password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return null;

        var employee = await _repository.GetByEmailAsync(email.Trim());

        if (employee == null || !employee.IsWorking || string.IsNullOrWhiteSpace(employee.Password))
            return null;

        return VerifyPassword(password, employee.Password) ? employee : null;
    }

    /// <summary>
    /// Nhân viên tự đổi mật khẩu của chính mình (phải nhập đúng mật khẩu hiện tại).
    /// </summary>
    public async Task ChangePasswordAsync(int employeeId, string? oldPassword, string? newPassword)
    {
        ValidationHelper.ValidateId(employeeId, "nhân viên");

        if (string.IsNullOrEmpty(oldPassword))
            throw new Exception("Vui lòng nhập mật khẩu hiện tại.");
        ValidatePassword(newPassword, "Mật khẩu mới");

        string? stored = await _repository.GetPasswordHashAsync(employeeId);
        if (string.IsNullOrWhiteSpace(stored) || !VerifyPassword(oldPassword, stored))
            throw new Exception("Mật khẩu hiện tại không đúng.");

        if (oldPassword == newPassword)
            throw new Exception("Mật khẩu mới phải khác mật khẩu hiện tại.");

        if (!await _repository.UpdatePasswordAsync(employeeId, HashPassword(newPassword!)))
            throw new Exception("Không thể đổi mật khẩu.");
    }

    // ===== Quản lý nhân viên (dành cho quản trị viên) =====

    /// <summary>Tìm kiếm, lọc (vai trò, tình trạng, họ tên/email) và phân trang.</summary>
    public async Task<PagedResult<EmployeeDTO>> ListAsync(EmployeeSearchInput input)
    {
        input ??= new EmployeeSearchInput();
        input.Page = Math.Max(1, input.Page);
        input.PageSize = Math.Clamp(input.PageSize, 1, MaxPageSize);
        input.SearchValue = (input.SearchValue ?? string.Empty).Trim();
        input.Role = ValidRoles.Contains(input.Role) ? input.Role : string.Empty;

        var result = await _repository.ListAsync(input);

        if (result.TotalCount > 0 && !result.Items.Any() && input.Page > 1)
        {
            input.Page = result.PageCount;
            result = await _repository.ListAsync(input);
        }
        return result;
    }

    public async Task<EmployeeDTO?> GetAsync(int id)
    {
        ValidationHelper.ValidateId(id, "nhân viên");
        return await _repository.GetAsync(id);
    }

    /// <summary>
    /// Bổ sung nhân viên mới kèm tài khoản: quản trị viên chọn vai trò và đặt mật khẩu ban đầu.
    /// </summary>
    /// <returns>Mã nhân viên vừa tạo.</returns>
    public async Task<int> AddAsync(Employee data, string? password)
    {
        await ValidateProfileAsync(data);
        data.Role = ValidateRole(data.Role);
        ValidatePassword(password, "Mật khẩu");

        data.Password = HashPassword(password!);
        data.IsWorking = true;

        int id = await _repository.AddAsync(data);
        if (id <= 0)
            throw new Exception("Không thể bổ sung nhân viên.");
        return id;
    }

    /// <summary>Cập nhật hồ sơ (không đổi mật khẩu, vai trò, tình trạng).</summary>
    public async Task UpdateAsync(Employee data)
    {
        if (data == null)
            throw new Exception("Dữ liệu nhân viên không được để trống.");
        ValidationHelper.ValidateId(data.EmployeeId, "nhân viên");

        if (await _repository.GetAsync(data.EmployeeId) == null)
            throw new Exception("Nhân viên không tồn tại.");

        await ValidateProfileAsync(data);

        if (!await _repository.UpdateAsync(data))
            throw new Exception("Không thể cập nhật thông tin nhân viên.");
    }

    /// <summary>
    /// Khóa (cho nghỉ việc) hoặc mở khóa tài khoản nhân viên.
    /// Không được tự khóa mình và không được khóa quản trị viên cuối cùng.
    /// </summary>
    /// <param name="actingEmployeeId">Mã nhân viên đang thực hiện thao tác.</param>
    public async Task SetWorkingStatusAsync(int id, bool isWorking, int actingEmployeeId)
    {
        ValidationHelper.ValidateId(id, "nhân viên");
        var employee = await _repository.GetAsync(id)
            ?? throw new Exception("Nhân viên không tồn tại.");

        if (employee.IsWorking == isWorking)
            throw new Exception(isWorking ? "Nhân viên này đang làm việc rồi." : "Nhân viên này đã nghỉ việc rồi.");

        if (!isWorking)
        {
            if (id == actingEmployeeId)
                throw new Exception("Bạn không thể tự khóa tài khoản của chính mình.");
            if (IsAdmin(employee.Role) && await _repository.CountActiveAdminsAsync() <= 1)
                throw new Exception("Đây là quản trị viên cuối cùng đang làm việc nên không thể khóa.");
        }

        if (!await _repository.UpdateWorkingStatusAsync(id, isWorking))
            throw new Exception("Không thể cập nhật tình trạng làm việc.");
    }

    /// <summary>
    /// Đổi vai trò của nhân viên. Không được tự hạ quyền mình và không được hạ quyền quản trị viên cuối cùng.
    /// </summary>
    public async Task SetRoleAsync(int id, string? role, int actingEmployeeId)
    {
        ValidationHelper.ValidateId(id, "nhân viên");
        string newRole = ValidateRole(role);
        var employee = await _repository.GetAsync(id)
            ?? throw new Exception("Nhân viên không tồn tại.");

        if (string.Equals(employee.Role?.Trim(), newRole, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Nhân viên đã có vai trò này rồi.");

        if (IsAdmin(employee.Role) && newRole != RoleAdmin)
        {
            if (id == actingEmployeeId)
                throw new Exception("Bạn không thể tự hạ quyền của chính mình.");
            if (employee.IsWorking && await _repository.CountActiveAdminsAsync() <= 1)
                throw new Exception("Đây là quản trị viên cuối cùng đang làm việc nên không thể hạ quyền.");
        }

        if (!await _repository.UpdateRoleAsync(id, newRole))
            throw new Exception("Không thể cập nhật vai trò.");
    }
    /// <summary>Số phiếu mượn nhân viên đã lập (dùng cho màn hình xác nhận xóa).</summary>
    public async Task<int> CountLoansAsync(int id)
    {
        ValidationHelper.ValidateId(id, "nhân viên");
        return await _repository.CountLoansAsync(id);
    }

    /// <summary>
    /// Xóa hẳn nhân viên. Không được tự xóa mình, không được xóa quản trị viên cuối cùng đang làm việc,
    /// và không được xóa nhân viên đã lập phiếu mượn (phải dùng Khóa để giữ lịch sử).
    /// </summary>
    public async Task DeleteAsync(int id, int actingEmployeeId)
    {
        ValidationHelper.ValidateId(id, "nhân viên");
        var employee = await _repository.GetAsync(id)
            ?? throw new Exception("Nhân viên không tồn tại.");

        if (id == actingEmployeeId)
            throw new Exception("Bạn không thể tự xóa tài khoản của chính mình.");

        if (employee.IsWorking && IsAdmin(employee.Role) && await _repository.CountActiveAdminsAsync() <= 1)
            throw new Exception("Đây là quản trị viên cuối cùng đang làm việc nên không thể xóa.");

        int loanCount = await _repository.CountLoansAsync(id);
        if (loanCount > 0)
            throw new Exception($"Nhân viên đã lập {loanCount} phiếu mượn nên không thể xóa (sẽ mất lịch sử mượn trả). " +
                                "Hãy dùng chức năng Khóa tài khoản để cho nghỉ việc.");

        bool success;
        try
        {
            success = await _repository.DeleteAsync(id);
        }
        catch (Exception)
        {
            // Ví dụ: vừa có phiếu mượn mới phát sinh trong lúc đang xóa
            throw new Exception("Không thể xóa nhân viên vì còn dữ liệu liên quan.");
        }

        if (!success)
            throw new Exception("Không thể xóa nhân viên.");
    }

    // ===== Hàm hỗ trợ =====

    /// <summary>Kiểm tra và chuẩn hóa hồ sơ nhân viên (không gồm vai trò và mật khẩu).</summary>
    private async Task ValidateProfileAsync(Employee data)
    {
        if (data == null)
            throw new Exception("Dữ liệu nhân viên không được để trống.");

        data.LastName = ValidationHelper.Required(data.LastName, "Họ", LastNameMaxLength);
        data.FirstName = ValidationHelper.Required(data.FirstName, "Tên đệm và tên", FirstNameMaxLength);

        data.Email = ValidationHelper.Required(data.Email, "Email", EmailMaxLength);
        ValidationHelper.ValidateEmail(data.Email);
        if (await _repository.ExistsEmailAsync(data.Email, data.EmployeeId))
            throw new Exception("Email đã được sử dụng bởi nhân viên khác.");

        if (data.DateOfBirth.HasValue && data.DateOfBirth.Value.Date > DateTime.Today)
            throw new Exception("Ngày sinh không được lớn hơn ngày hiện tại.");

        if (data.HireDate.HasValue && data.DateOfBirth.HasValue
            && data.HireDate.Value.Date < data.DateOfBirth.Value.Date)
            throw new Exception("Ngày vào làm không được trước ngày sinh.");

        data.Phone = ValidationHelper.Optional(data.Phone, "Số điện thoại", PhoneMaxLength);
        if (data.Phone != null)
            ValidationHelper.ValidatePhone(data.Phone);

        data.Address = ValidationHelper.Optional(data.Address, "Địa chỉ", AddressMaxLength);
    }

    /// <summary>Vai trò bắt buộc phải được chọn rõ ràng; trả về giá trị đã chuẩn hóa.</summary>
    private static string ValidateRole(string? role)
    {
        string r = (role ?? string.Empty).Trim().ToLowerInvariant();
        if (r.Length == 0)
            throw new Exception("Vui lòng chọn vai trò cho nhân viên.");
        if (!ValidRoles.Contains(r))
            throw new Exception("Vai trò không hợp lệ (chỉ chấp nhận admin hoặc employee).");
        return r;
    }

    private static void ValidatePassword(string? password, string fieldName)
    {
        if (string.IsNullOrEmpty(password))
            throw new Exception($"{fieldName} không được để trống.");
        if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
            throw new Exception($"{fieldName} phải từ {MinPasswordLength} đến {MaxPasswordLength} ký tự.");
    }

    private static bool IsAdmin(string? role)
        => string.Equals(role?.Trim(), RoleAdmin, StringComparison.OrdinalIgnoreCase);

    // Toàn bộ việc băm/so khớp mật khẩu nằm trong 2 hàm dưới đây:
    // sau này muốn nâng cấp lên băm có salt chỉ cần sửa 2 hàm này.

    /// <summary>Băm mật khẩu bằng SHA-256 (chuỗi Hex in hoa).</summary>
    private static string HashPassword(string password)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes);
    }

    /// <summary>So khớp mật khẩu nhập vào với chuỗi băm đã lưu (so sánh thời gian cố định).</summary>
    private static bool VerifyPassword(string password, string storedHash)
    {
        byte[] stored = Encoding.UTF8.GetBytes(storedHash.Trim().ToUpperInvariant());
        byte[] input = Encoding.UTF8.GetBytes(HashPassword(password));
        return CryptographicOperations.FixedTimeEquals(stored, input);
    }
}