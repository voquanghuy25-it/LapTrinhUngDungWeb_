using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.BusinessLayer;

/// <summary>
/// Cung cấp các chức năng nghiệp vụ liên quan đến loại độc giả (<see cref="MemberType"/>):
/// kiểm tra tính hợp lệ của dữ liệu và điều phối các thao tác xuống tầng dữ liệu.
/// Quy ước chung: khi dữ liệu hoặc thao tác không hợp lệ thì ném <see cref="Exception"/> kèm thông báo lỗi.
/// </summary>
public class MemberTypeService
{
    private readonly IMemberTypeRepository _repository;

    public MemberTypeService(IMemberTypeRepository repository)
    {
        _repository = repository
            ?? throw new Exception("Không có đối tượng xử lý dữ liệu loại độc giả.");
    }

    public async Task<IEnumerable<MemberType>> ListAsync()
    {
        return await _repository.ListAsync();
    }

    public async Task<IEnumerable<MemberType>> SearchAsync(string? keyword)
    {
        var all = await _repository.ListAsync();
        if (string.IsNullOrWhiteSpace(keyword))
            return all;

        keyword = keyword.Trim();
        return all.Where(x =>
            x.TypeName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<MemberType?> GetAsync(int id)
    {
        ValidationHelper.ValidateId(id, "loại độc giả");
        return await _repository.GetAsync(id);
    }

    public async Task<int> AddAsync(MemberType data)
    {
        await ValidateAsync(data);

        int id = await _repository.AddAsync(data);
        if (id <= 0)
            throw new Exception("Không thể bổ sung loại độc giả.");

        return id;
    }

    public async Task UpdateAsync(MemberType data)
    {
        await ValidateAsync(data);
        ValidationHelper.ValidateId(data.MemberTypeId, "loại độc giả");

        var existing = await _repository.GetAsync(data.MemberTypeId);
        if (existing == null)
            throw new Exception("Loại độc giả không tồn tại.");

        bool success = await _repository.UpdateAsync(data);
        if (!success)
            throw new Exception("Không thể cập nhật thông tin loại độc giả.");
    }

    public async Task DeleteAsync(int id)
    {
        ValidationHelper.ValidateId(id, "loại độc giả");

        var existing = await _repository.GetAsync(id);
        if (existing == null)
            throw new Exception("Loại độc giả không tồn tại.");

        if (await _repository.InUseAsync(id))
            throw new Exception("Loại độc giả đã có độc giả nên không thể xóa.");

        bool success = await _repository.DeleteAsync(id);
        if (!success)
            throw new Exception("Không thể xóa loại độc giả.");
    }

    public async Task<bool> InUseAsync(int id)
    {
        ValidationHelper.ValidateId(id, "loại độc giả");
        return await _repository.InUseAsync(id);
    }

    private async Task ValidateAsync(MemberType data)
    {
        if (data == null)
            throw new Exception("Dữ liệu loại độc giả không được để trống.");

        data.TypeName = ValidationHelper.Required(data.TypeName, "Tên loại độc giả", 100);

        if (data.MaxActiveLoans < 0)
            throw new Exception("Số sách được mượn tối đa không được nhỏ hơn 0.");
        if (data.LoanPeriodDays <= 0)
            throw new Exception("Số ngày mượn phải lớn hơn 0.");
        if (data.MaxRenewals < 0)
            throw new Exception("Số lần gia hạn tối đa không được nhỏ hơn 0.");

        // Tên loại độc giả phải duy nhất (khớp ràng buộc UQ_MemberTypes_TypeName)
        var all = await _repository.ListAsync();
        bool duplicated = all.Any(x => x.MemberTypeId != data.MemberTypeId
            && string.Equals(x.TypeName, data.TypeName, StringComparison.OrdinalIgnoreCase));
        if (duplicated)
            throw new Exception("Tên loại độc giả đã tồn tại.");
    }
}