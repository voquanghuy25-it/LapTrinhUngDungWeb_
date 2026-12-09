using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.Constants;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.BusinessLayer;

/// <summary>
/// Cung cấp các chức năng nghiệp vụ liên quan đến độc giả (<see cref="Member"/>):
/// tìm kiếm/lọc/phân trang, bổ sung, cập nhật thông tin, khóa/mở khóa, gia hạn thẻ và xóa.
/// Quy ước chung: khi dữ liệu hoặc thao tác không hợp lệ thì ném <see cref="Exception"/> kèm thông báo lỗi.
/// </summary>
public class MemberService
{
    /// <summary>Thời hạn thẻ (tháng) được cấp khi bổ sung độc giả mới.</summary>
    private const int DefaultCardValidityMonths = 12;

    // Độ dài tối đa của các trường (hãy đối chiếu với script CSDL)
    private const int MemberCodeMaxLength = 30;
    private const int FullNameMaxLength = 200;
    private const int EmailMaxLength = 150;
    private const int AddressMaxLength = 300;
    private const int OrganizationMaxLength = 200;
    private const int NotesMaxLength = 500;

    private const int MaxPageSize = 100;

    private static readonly string[] ValidStatuses =
    {
        DatabaseConstants.MEMBERS_MEMBERSTATUS_ACTIVE,
        DatabaseConstants.MEMBERS_MEMBERSTATUS_SUSPENDED,
        DatabaseConstants.MEMBERS_MEMBERSTATUS_EXPIRED,
        DatabaseConstants.MEMBERS_MEMBERSTATUS_CLOSED
    };

    private static readonly string[] ValidGenders =
    {
        DatabaseConstants.MEMBERS_GENDER_MALE,
        DatabaseConstants.MEMBERS_GENDER_FEMALE,
        DatabaseConstants.MEMBERS_GENDER_OTHER
    };

    private readonly IMemberRepository _repository;
    private readonly IMemberTypeRepository _memberTypeRepository;

    public MemberService(IMemberRepository repository, IMemberTypeRepository memberTypeRepository)
    {
        _repository = repository
            ?? throw new Exception("Không có đối tượng xử lý dữ liệu độc giả.");
        _memberTypeRepository = memberTypeRepository
            ?? throw new Exception("Không có đối tượng xử lý dữ liệu loại độc giả.");
    }

    /// <summary>
    /// Tìm kiếm, lọc (loại độc giả, trạng thái, tên tương đối) và phân trang danh sách độc giả.
    /// Tham số không hợp lệ được chuẩn hóa; nếu trang yêu cầu vượt quá số trang thì trả về trang cuối.
    /// </summary>
    public async Task<PagedResult<MemberDTO>> ListAsync(MemberSearchInput input)
    {
        input ??= new MemberSearchInput();

        input.Page = Math.Max(1, input.Page);
        input.PageSize = Math.Clamp(input.PageSize, 1, MaxPageSize);
        input.SearchValue = (input.SearchValue ?? string.Empty).Trim();
        input.MemberTypeId = Math.Max(0, input.MemberTypeId);
        input.MemberStatus = ValidStatuses.Contains(input.MemberStatus) ? input.MemberStatus : string.Empty;

        var result = await _repository.ListAsync(input);

        // Trang yêu cầu vượt quá số trang (ví dụ vừa xóa dòng cuối của trang cuối): lấy lại trang cuối
        if (result.TotalCount > 0 && !result.Items.Any() && input.Page > 1)
        {
            input.Page = result.PageCount;
            result = await _repository.ListAsync(input);
        }

        return result;
    }

    /// <summary>Lấy thông tin một độc giả theo mã; null nếu không tồn tại.</summary>
    public async Task<MemberDTO?> GetAsync(int id)
    {
        ValidationHelper.ValidateId(id, "độc giả");
        return await _repository.GetAsync(id);
    }

    /// <summary>
    /// Bổ sung độc giả mới. Hệ thống tự gán ngày đăng ký (hiện tại), trạng thái Active
    /// và ngày hết hạn sau <see cref="DefaultCardValidityMonths"/> tháng (giá trị người dùng nhập bị bỏ qua).
    /// </summary>
    public async Task<int> AddAsync(Member data)
    {
        await ValidateAsync(data, existingMemberTypeId: null);

        DateTime now = DateTime.Now;
        data.RegisteredAt = now;
        data.ExpiredAt = now.Date.AddMonths(DefaultCardValidityMonths);
        data.MemberStatus = DatabaseConstants.MEMBERS_MEMBERSTATUS_ACTIVE;

        int id = await _repository.AddAsync(data);
        if (id <= 0)
            throw new Exception("Không thể bổ sung độc giả.");

        return id;
    }

    /// <summary>
    /// Cập nhật thông tin cá nhân. Không thay đổi trạng thái thẻ và ngày hết hạn
    /// (chỉ đổi qua <see cref="LockAsync"/>, <see cref="UnlockAsync"/>, <see cref="RenewAsync"/>).
    /// </summary>
    public async Task UpdateAsync(Member data)
    {
        if (data == null)
            throw new Exception("Dữ liệu độc giả không được để trống.");
        ValidationHelper.ValidateId(data.MemberId, "độc giả");

        var existing = await _repository.GetAsync(data.MemberId);
        if (existing == null)
            throw new Exception("Độc giả không tồn tại.");

        await ValidateAsync(data, existing.MemberTypeId);

        bool success = await _repository.UpdateAsync(data);
        if (!success)
            throw new Exception("Không thể cập nhật thông tin độc giả.");
    }

    /// <summary>Khóa thẻ (Active -> Suspended).</summary>
    public async Task LockAsync(int id)
    {
        ValidationHelper.ValidateId(id, "độc giả");

        var existing = await _repository.GetAsync(id);
        if (existing == null)
            throw new Exception("Độc giả không tồn tại.");

        if (existing.MemberStatus == DatabaseConstants.MEMBERS_MEMBERSTATUS_SUSPENDED)
            throw new Exception("Thẻ độc giả đã bị khóa.");
        if (existing.MemberStatus != DatabaseConstants.MEMBERS_MEMBERSTATUS_ACTIVE)
            throw new Exception("Chỉ có thể khóa thẻ đang ở trạng thái hoạt động.");

        bool success = await _repository.UpdateStatusAsync(id, DatabaseConstants.MEMBERS_MEMBERSTATUS_SUSPENDED);
        if (!success)
            throw new Exception("Không thể khóa thẻ độc giả.");
    }

    /// <summary>Mở khóa thẻ (Suspended -> Active). Không mở khóa được khi thẻ đã quá hạn (cần gia hạn trước).</summary>
    public async Task UnlockAsync(int id)
    {
        ValidationHelper.ValidateId(id, "độc giả");

        var existing = await _repository.GetAsync(id);
        if (existing == null)
            throw new Exception("Độc giả không tồn tại.");

        if (existing.MemberStatus != DatabaseConstants.MEMBERS_MEMBERSTATUS_SUSPENDED)
            throw new Exception("Chỉ có thể mở khóa thẻ đang bị khóa.");
        if (existing.ExpiredAt.HasValue && existing.ExpiredAt.Value.Date < DateTime.Today)
            throw new Exception("Thẻ độc giả đã hết hạn, cần gia hạn thẻ trước khi mở khóa.");

        bool success = await _repository.UpdateStatusAsync(id, DatabaseConstants.MEMBERS_MEMBERSTATUS_ACTIVE);
        if (!success)
            throw new Exception("Không thể mở khóa thẻ độc giả.");
    }

    /// <summary>
    /// Gia hạn thẻ: đặt ngày hết hạn mới. Thẻ Expired trở lại Active; thẻ Suspended giữ nguyên;
    /// thẻ Closed không gia hạn được.
    /// </summary>
    public async Task RenewAsync(int id, DateTime newExpiredAt)
    {
        ValidationHelper.ValidateId(id, "độc giả");

        var existing = await _repository.GetAsync(id);
        if (existing == null)
            throw new Exception("Độc giả không tồn tại.");

        if (existing.MemberStatus == DatabaseConstants.MEMBERS_MEMBERSTATUS_CLOSED)
            throw new Exception("Thẻ độc giả đã đóng nên không thể gia hạn.");

        // Ngày hết hạn mới phải sau mốc: hôm nay, hoặc ngày hết hạn hiện tại nếu thẻ vẫn còn hạn
        DateTime baseDate = DateTime.Today;
        if (existing.ExpiredAt.HasValue && existing.ExpiredAt.Value.Date > baseDate)
            baseDate = existing.ExpiredAt.Value.Date;
        if (newExpiredAt.Date <= baseDate)
            throw new Exception($"Ngày hết hạn mới phải sau ngày {baseDate:dd/MM/yyyy}.");

        // Khớp ràng buộc: ngày hết hạn phải lớn hơn hoặc bằng ngày đăng ký
        if (newExpiredAt.Date < existing.RegisteredAt.Date)
            throw new Exception("Ngày hết hạn không được nhỏ hơn ngày đăng ký.");

        string status = existing.MemberStatus == DatabaseConstants.MEMBERS_MEMBERSTATUS_EXPIRED
            ? DatabaseConstants.MEMBERS_MEMBERSTATUS_ACTIVE
            : existing.MemberStatus;

        bool success = await _repository.RenewAsync(id, newExpiredAt.Date, status);
        if (!success)
            throw new Exception("Không thể gia hạn thẻ độc giả.");
    }

    /// <summary>Xóa độc giả. Chỉ xóa được khi độc giả tồn tại và chưa có phiếu mượn nào.</summary>
    public async Task DeleteAsync(int id)
    {
        ValidationHelper.ValidateId(id, "độc giả");

        var existing = await _repository.GetAsync(id);
        if (existing == null)
            throw new Exception("Độc giả không tồn tại.");

        if (await _repository.InUseAsync(id))
            throw new Exception("Độc giả đã có phiếu mượn nên không thể xóa.");

        bool success = await _repository.DeleteAsync(id);
        if (!success)
            throw new Exception("Không thể xóa độc giả.");
    }

    /// <summary>
    /// Kiểm tra dữ liệu cá nhân và chuẩn hóa chuỗi (mã thẻ viết hoa; trường không bắt buộc để trống thành null).
    /// </summary>
    /// <param name="existingMemberTypeId">Loại độc giả hiện tại khi đang sửa; null khi thêm mới.</param>
    private async Task ValidateAsync(Member data, int? existingMemberTypeId)
    {
        if (data == null)
            throw new Exception("Dữ liệu độc giả không được để trống.");

        // Mã thẻ: bắt buộc, đúng định dạng, không trùng
        data.MemberCode = ValidationHelper.Required(data.MemberCode, "Mã thẻ độc giả", MemberCodeMaxLength).ToUpperInvariant();
        ValidationHelper.ValidateCode(data.MemberCode, "Mã thẻ độc giả");
        if (await _repository.CodeExistsAsync(data.MemberCode, data.MemberId))
            throw new Exception("Mã thẻ độc giả đã tồn tại.");

        data.FullName = ValidationHelper.Required(data.FullName, "Họ và tên", FullNameMaxLength);

        // Loại độc giả: phải tồn tại; chỉ chọn loại đang sử dụng (trừ khi giữ nguyên loại cũ)
        if (data.MemberTypeId <= 0)
            throw new Exception("Vui lòng chọn loại độc giả.");
        var memberType = await _memberTypeRepository.GetAsync(data.MemberTypeId);
        if (memberType == null)
            throw new Exception("Loại độc giả không tồn tại.");
        if (!memberType.IsActive && existingMemberTypeId != data.MemberTypeId)
            throw new Exception("Loại độc giả đã ngưng sử dụng, vui lòng chọn loại khác.");

        if (data.DateOfBirth.HasValue && data.DateOfBirth.Value.Date > DateTime.Today)
            throw new Exception("Ngày sinh không được lớn hơn ngày hiện tại.");

        data.Gender = string.IsNullOrWhiteSpace(data.Gender) ? null : data.Gender.Trim();
        if (data.Gender != null && !ValidGenders.Contains(data.Gender))
            throw new Exception("Giới tính không hợp lệ.");

        data.Email = ValidationHelper.Optional(data.Email, "Email", EmailMaxLength);
        if (data.Email != null)
            ValidationHelper.ValidateEmail(data.Email);

        data.Phone = ValidationHelper.Optional(data.Phone, "Số điện thoại", 20);
        if (data.Phone != null)
            ValidationHelper.ValidatePhone(data.Phone);

        data.Address = ValidationHelper.Optional(data.Address, "Địa chỉ", AddressMaxLength);
        data.Organization = ValidationHelper.Optional(data.Organization, "Cơ quan/đơn vị", OrganizationMaxLength);
        data.Notes = ValidationHelper.Optional(data.Notes, "Ghi chú", NotesMaxLength);
    }
}