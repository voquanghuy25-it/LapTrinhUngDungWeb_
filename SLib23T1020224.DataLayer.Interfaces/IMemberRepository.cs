
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.Interfaces;

/// <summary>
/// Repository xử lý dữ liệu độc giả.
/// Không kế thừa ICommonRepository vì có các nghiệp vụ riêng.
/// </summary>
public interface IMemberRepository
{
    Task<PagedResult<MemberDTO>> ListAsync(MemberSearchInput input);

    Task<MemberDTO?> GetAsync(int id);

    Task<int> AddAsync(Member data);

    Task<bool> UpdateAsync(Member data);

    Task<bool> UpdateStatusAsync(int id, string memberStatus);

    Task<bool> RenewAsync(int id, DateTime expiredAt, string memberStatus);

    Task<bool> DeleteAsync(int id);

    Task<bool> InUseAsync(int id);

    Task<bool> CodeExistsAsync(string memberCode, int excludeId);
}
