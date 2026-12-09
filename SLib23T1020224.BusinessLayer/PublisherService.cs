using System.Net.Mail;
using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.BusinessLayer;

/// <summary>
/// Cung cấp các chức năng nghiệp vụ liên quan đến nhà xuất bản (<see cref="Publisher"/>):
/// kiểm tra tính hợp lệ của dữ liệu và điều phối các thao tác xuống tầng dữ liệu.
/// Quy ước chung: khi dữ liệu hoặc thao tác không hợp lệ thì ném <see cref="Exception"/> kèm thông báo lỗi.
/// </summary>
public class PublisherService
{
    /// <summary>
    /// Số ký tự tối đa của tên nhà xuất bản (theo cột <c>PublisherName</c> trong CSDL).
    /// </summary>
    private const int PublisherNameMaxLength = 200;

    /// <summary>
    /// Số ký tự tối đa của địa chỉ (theo cột <c>Address</c> trong CSDL).
    /// </summary>
    private const int AddressMaxLength = 500;

    /// <summary>
    /// Số ký tự tối đa của số điện thoại (theo cột <c>Phone</c> trong CSDL).
    /// </summary>
    private const int PhoneMaxLength = 50;

    /// <summary>
    /// Số ký tự tối đa của email (theo cột <c>Email</c> trong CSDL).
    /// </summary>
    private const int EmailMaxLength = 150;

    /// <summary>
    /// Số ký tự tối đa của website (theo cột <c>Website</c> trong CSDL).
    /// </summary>
    private const int WebsiteMaxLength = 200;

    private readonly IPublisherRepository _publisherRepository;

    /// <summary>
    /// Khởi tạo dịch vụ nghiệp vụ nhà xuất bản.
    /// </summary>
    /// <param name="publisherRepository">Đối tượng xử lý dữ liệu nhà xuất bản ở tầng dữ liệu.</param>
    /// <exception cref="Exception">Ném ra khi <paramref name="publisherRepository"/> là <c>null</c>.</exception>
    public PublisherService(IPublisherRepository publisherRepository)
    {
        _publisherRepository = publisherRepository
            ?? throw new Exception("Không có đối tượng xử lý dữ liệu nhà xuất bản.");
    }

    /// <summary>
    /// Lấy danh sách toàn bộ nhà xuất bản.
    /// </summary>
    /// <returns>Danh sách nhà xuất bản (rỗng nếu chưa có dữ liệu).</returns>
    public async Task<IEnumerable<Publisher>> ListAsync()
    {
        return await _publisherRepository.ListAsync();
    }

    /// <summary>
    /// Lấy thông tin một nhà xuất bản theo mã.
    /// </summary>
    /// <param name="id">Mã nhà xuất bản (phải lớn hơn 0).</param>
    /// <returns>Nhà xuất bản tìm được; <c>null</c> nếu không tồn tại.</returns>
    /// <exception cref="Exception">Ném ra khi mã nhà xuất bản không hợp lệ.</exception>
    public async Task<Publisher?> GetAsync(int id)
    {
        ValidateId(id);
        return await _publisherRepository.GetAsync(id);
    }

    /// <summary>
    /// Bổ sung một nhà xuất bản mới.
    /// </summary>
    /// <param name="data">Thông tin nhà xuất bản cần bổ sung (mã nhà xuất bản do hệ thống tự sinh).</param>
    /// <returns>Mã của nhà xuất bản vừa được bổ sung.</returns>
    /// <exception cref="Exception">Ném ra khi dữ liệu không hợp lệ hoặc không bổ sung được.</exception>
    public async Task<int> AddAsync(Publisher data)
    {
        ValidatePublisher(data);

        int id = await _publisherRepository.AddAsync(data);
        if (id <= 0)
            throw new Exception("Không thể bổ sung nhà xuất bản.");

        return id;
    }

    /// <summary>
    /// Cập nhật thông tin một nhà xuất bản đã có.
    /// </summary>
    /// <param name="data">Thông tin mới của nhà xuất bản (xác định qua <see cref="Publisher.PublisherId"/>).</param>
    /// <exception cref="Exception">Ném ra khi dữ liệu không hợp lệ, nhà xuất bản không tồn tại hoặc không cập nhật được.</exception>
    public async Task UpdateAsync(Publisher data)
    {
        ValidatePublisher(data);
        ValidateId(data.PublisherId);

        var existing = await _publisherRepository.GetAsync(data.PublisherId);
        if (existing == null)
            throw new Exception("Nhà xuất bản không tồn tại.");

        bool success = await _publisherRepository.UpdateAsync(data);
        if (!success)
            throw new Exception("Không thể cập nhật thông tin nhà xuất bản.");
    }

    /// <summary>
    /// Xóa một nhà xuất bản. Chỉ được xóa khi nhà xuất bản tồn tại và chưa được sách nào sử dụng.
    /// </summary>
    /// <param name="id">Mã nhà xuất bản cần xóa.</param>
    /// <exception cref="Exception">Ném ra khi mã không hợp lệ, nhà xuất bản không tồn tại, đang được sử dụng hoặc không xóa được.</exception>
    public async Task DeleteAsync(int id)
    {
        ValidateId(id);

        var existing = await _publisherRepository.GetAsync(id);
        if (existing == null)
            throw new Exception("Nhà xuất bản không tồn tại.");

        if (await _publisherRepository.InUseAsync(id))
            throw new Exception("Nhà xuất bản đang được sử dụng trong dữ liệu sách nên không thể xóa.");

        bool success = await _publisherRepository.DeleteAsync(id);
        if (!success)
            throw new Exception("Không thể xóa nhà xuất bản.");
    }

    /// <summary>
    /// Kiểm tra một nhà xuất bản có đang được dữ liệu khác (sách) sử dụng hay không.
    /// </summary>
    /// <param name="id">Mã nhà xuất bản cần kiểm tra.</param>
    /// <returns><c>true</c> nếu đang được sử dụng; ngược lại <c>false</c>.</returns>
    /// <exception cref="Exception">Ném ra khi mã nhà xuất bản không hợp lệ.</exception>
    public async Task<bool> InUseAsync(int id)
    {
        ValidateId(id);
        return await _publisherRepository.InUseAsync(id);
    }

    /// <summary>
    /// Kiểm tra mã nhà xuất bản hợp lệ (phải lớn hơn 0).
    /// </summary>
    private static void ValidateId(int id)
    {
        if (id <= 0)
            throw new Exception("Mã nhà xuất bản không hợp lệ.");
    }

    /// <summary>
    /// Kiểm tra tính hợp lệ của dữ liệu nhà xuất bản và chuẩn hóa các trường chuỗi
    /// (cắt khoảng trắng thừa hai đầu; các trường tùy chọn rỗng được đổi thành <c>null</c>).
    /// </summary>
    /// <param name="data">Dữ liệu nhà xuất bản cần kiểm tra.</param>
    /// <exception cref="Exception">Ném ra khi dữ liệu không hợp lệ.</exception>
    private static void ValidatePublisher(Publisher data)
    {
        if (data == null)
            throw new Exception("Dữ liệu nhà xuất bản không được để trống.");

        // Chuẩn hóa chuỗi
        data.PublisherName = (data.PublisherName ?? string.Empty).Trim();
        data.Address = string.IsNullOrWhiteSpace(data.Address) ? null : data.Address.Trim();
        data.Phone = string.IsNullOrWhiteSpace(data.Phone) ? null : data.Phone.Trim();
        data.Email = string.IsNullOrWhiteSpace(data.Email) ? null : data.Email.Trim();
        data.Website = string.IsNullOrWhiteSpace(data.Website) ? null : data.Website.Trim();

        // Tên nhà xuất bản: bắt buộc, tối đa 200 ký tự
        if (data.PublisherName.Length == 0)
            throw new Exception("Tên nhà xuất bản không được để trống.");
        if (data.PublisherName.Length > PublisherNameMaxLength)
            throw new Exception($"Tên nhà xuất bản không được vượt quá {PublisherNameMaxLength} ký tự.");

        // Địa chỉ: tối đa 500 ký tự
        if (data.Address != null && data.Address.Length > AddressMaxLength)
            throw new Exception($"Địa chỉ không được vượt quá {AddressMaxLength} ký tự.");

        // Số điện thoại: tối đa 50 ký tự
        if (data.Phone != null && data.Phone.Length > PhoneMaxLength)
            throw new Exception($"Số điện thoại không được vượt quá {PhoneMaxLength} ký tự.");

        // Email: tối đa 150 ký tự và đúng định dạng nếu có nhập
        if (data.Email != null)
        {
            if (data.Email.Length > EmailMaxLength)
                throw new Exception($"Email không được vượt quá {EmailMaxLength} ký tự.");
            if (!MailAddress.TryCreate(data.Email, out _))
                throw new Exception("Địa chỉ email không hợp lệ.");
        }

        // Website: tối đa 200 ký tự
        if (data.Website != null && data.Website.Length > WebsiteMaxLength)
            throw new Exception($"Website không được vượt quá {WebsiteMaxLength} ký tự.");
    }
}