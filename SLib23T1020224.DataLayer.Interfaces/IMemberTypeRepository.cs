
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.Interfaces;

/// <summary>
/// Repository xử lý dữ liệu bảng MemberTypes.
/// </summary>
public interface IMemberTypeRepository : ICommonRepository<MemberType>
{
    /// <summary>
    /// Kiểm tra loại độc giả có đang được sử dụng hay không.
    /// </summary>
    Task<bool> InUseAsync(int id);
}
