using System.Text.RegularExpressions;
using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.BusinessLayer;

public class BookService
{
    private const int TitleMaxLength = 300;
    private const int SubtitleMaxLength = 300;
    private const int IsbnMaxLength = 20;
    private const int EditionMaxLength = 50;
    private const int DescriptionMaxLength = 2000;
    private const int CoverImagePathMaxLength = 500;

    private const int MinPublicationYear = 1000;
    private const int MaxPublicationYear = 9999;
    private const int MaxPageSize = 100;

    private readonly IBookRepository _repository;
    private readonly IPublisherRepository _publisherRepository;
    private readonly ILanguageRepository _languageRepository;
    private readonly IAuthorRepository _authorRepository;
    private readonly ICategoryRepository _categoryRepository;

    public BookService(IBookRepository repository,
                       IPublisherRepository publisherRepository,
                       ILanguageRepository languageRepository,
                       IAuthorRepository authorRepository,
                       ICategoryRepository categoryRepository)
    {
        _repository = repository ?? throw new Exception("Không có đối tượng xử lý dữ liệu đầu sách.");
        _publisherRepository = publisherRepository ?? throw new Exception("Không có đối tượng xử lý dữ liệu nhà xuất bản.");
        _languageRepository = languageRepository ?? throw new Exception("Không có đối tượng xử lý dữ liệu ngôn ngữ.");
        _authorRepository = authorRepository ?? throw new Exception("Không có đối tượng xử lý dữ liệu tác giả.");
        _categoryRepository = categoryRepository ?? throw new Exception("Không có đối tượng xử lý dữ liệu thể loại.");
    }

    // [NGHIỆP VỤ: CHUẨN HÓA THAM SỐ TÌM KIẾM & LẤY DANH SÁCH PHÂN TRANG]
    public async Task<PagedResult<BookDTO>> ListAsync(BookSearchInput input)
    {
        input ??= new BookSearchInput();

        input.Page = Math.Max(1, input.Page);
        input.PageSize = Math.Clamp(input.PageSize, 1, MaxPageSize);
        input.SearchValue = (input.SearchValue ?? string.Empty).Trim();
        input.CategoryId = Math.Max(0, input.CategoryId);
        input.PublisherId = Math.Max(0, input.PublisherId);
        input.LanguageId = Math.Max(0, input.LanguageId);
        input.StockStatus = (input.StockStatus ?? string.Empty).Trim().ToLowerInvariant();

        var result = await _repository.ListAsync(input);

        // Nếu người dùng đứng ở trang lớn hơn tổng số trang thực tế (do vừa xóa bớt sách), tự lùi về trang cuối
        if (result.TotalCount > 0 && !result.Items.Any() && input.Page > 1)
        {
            input.Page = result.PageCount;
            result = await _repository.ListAsync(input);
        }

        return result;
    }

    // [NGHIỆP VỤ: XEM THÔNG TIN 1 ĐẦU SÁCH]
    public async Task<BookDTO?> GetAsync(int id)
    {
        ValidationHelper.ValidateId(id, "đầu sách");
        return await _repository.GetAsync(id);
    }

    // [NGHIỆP VỤ: LẤY 10 LƯỢT MƯỢN GẦN NHẤT CHO TRANG CHI TIẾT ĐẦU SÁCH]
    public async Task<List<BookLoanHistoryDTO>> GetRecentLoansAsync(int bookId, int top = 10)
    {
        ValidationHelper.ValidateId(bookId, "đầu sách");
        return await _repository.ListRecentLoansAsync(bookId, top);
    }

    // [NGHIỆP VỤ: BỔ SUNG ĐẦU SÁCH MỚI]
    public async Task<int> AddAsync(Book data, string? newPublisherName = null, string? newLanguageName = null)
    {
        // Bước 1: Nếu chọn NXB/Ngôn ngữ "Khác (-1)", tự thêm hoặc khôi phục vào danh mục trước
        await ResolveCustomPublisherAndLanguageAsync(data, newPublisherName, newLanguageName);
        // Bước 2: Kiểm tra hợp lệ dữ liệu & kiểm tra trùng mã ISBN
        await ValidateAsync(data, existingPublisherId: null, existingLanguageId: null);

        data.IsActive = true;
        data.CreatedAt = DateTime.Now;
        data.UpdatedAt = null;

        try
        {
            int id = await _repository.AddAsync(data);
            if (id <= 0)
                throw new Exception("Không thể bổ sung đầu sách.");

            return id;
        }
        // Chặn lỗi trùng Unique Index ISBN từ SQL Server nếu 2 người lưu cùng lúc
        catch (Exception ex) when (ex.Message.Contains("UX_Books_ISBN"))
        {
            throw new Exception($"Mã ISBN \"{data.ISBN}\" đã tồn tại trong hệ thống.");
        }
    }

    // [NGHIỆP VỤ: CẬP NHẬT THÔNG TIN ĐẦU SÁCH]
    public async Task UpdateAsync(Book data, string? newPublisherName = null, string? newLanguageName = null)
    {
        if (data == null)
            throw new Exception("Dữ liệu đầu sách không được để trống.");
        ValidationHelper.ValidateId(data.BookId, "đầu sách");

        // Chỉ cho phép sửa đầu sách đang lưu hành (IsActive = 1)
        var existing = await GetActiveBookAsync(data.BookId);

        await ResolveCustomPublisherAndLanguageAsync(data, newPublisherName, newLanguageName);
        await ValidateAsync(data, existing.PublisherId, existing.LanguageId);

        try
        {
            bool success = await _repository.UpdateAsync(data);
            if (!success)
                throw new Exception("Không thể cập nhật thông tin đầu sách.");
        }
        catch (Exception ex) when (ex.Message.Contains("UX_Books_ISBN"))
        {
            throw new Exception($"Mã ISBN \"{data.ISBN}\" đã thuộc về một đầu sách khác trong hệ thống.");
        }
    }

    // [NGHIỆP VỤ: XÓA MỀM ĐẦU SÁCH CÓ KIỂM SOÁT]
    public async Task DeleteAsync(int id)
    {
        ValidationHelper.ValidateId(id, "đầu sách");
        await GetActiveBookAsync(id);

        // Quy tắc nghiệp vụ: Không được xóa đầu sách khi còn bản sao đang cho độc giả mượn
        if (await _repository.HasCopyOnLoanAsync(id))
            throw new Exception("Đầu sách còn bản sao đang được mượn nên không thể xóa.");

        bool success = await _repository.SoftDeleteAsync(id);
        if (!success)
            throw new Exception("Không thể xóa đầu sách.");
    }

    public async Task<IEnumerable<Author>> GetAuthorsAsync(int bookId)
    {
        ValidationHelper.ValidateId(bookId, "đầu sách");
        return await _repository.ListAuthorsAsync(bookId);
    }

    public async Task<IEnumerable<Category>> GetCategoriesAsync(int bookId)
    {
        ValidationHelper.ValidateId(bookId, "đầu sách");
        return await _repository.ListCategoriesAsync(bookId);
    }

    // [NGHIỆP VỤ: GÁN / GỠ TÁC GIẢ CHO ĐẦU SÁCH]
    public async Task SaveAuthorsAsync(int bookId, IEnumerable<int>? authorIds)
    {
        ValidationHelper.ValidateId(bookId, "đầu sách");
        await GetActiveBookAsync(bookId);

        var ids = (authorIds ?? Enumerable.Empty<int>()).Where(x => x > 0).Distinct().ToList();
        foreach (int id in ids)
        {
            if (await _authorRepository.GetAsync(id) == null)
                throw new Exception("Có tác giả được chọn không tồn tại.");
        }

        await _repository.SaveAuthorsAsync(bookId, ids);
    }

    // [NGHIỆP VỤ: GÁN / GỠ PHÂN LOẠI CHO ĐẦU SÁCH]
    public async Task SaveCategoriesAsync(int bookId, IEnumerable<int>? categoryIds)
    {
        ValidationHelper.ValidateId(bookId, "đầu sách");
        await GetActiveBookAsync(bookId);

        var ids = (categoryIds ?? Enumerable.Empty<int>()).Where(x => x > 0).Distinct().ToList();
        foreach (int id in ids)
        {
            if (await _categoryRepository.GetAsync(id) == null)
                throw new Exception("Có phân loại được chọn không tồn tại.");
        }

        await _repository.SaveCategoriesAsync(bookId, ids);
    }

    // Kiểm tra đầu sách có tồn tại và đang lưu hành hay không
    private async Task<BookDTO> GetActiveBookAsync(int id)
    {
        var book = await _repository.GetAsync(id);
        if (book == null)
            throw new Exception("Đầu sách không tồn tại.");
        if (!book.IsActive)
            throw new Exception("Đầu sách đã ngừng lưu hành.");
        return book;
    }

    // [NGHIỆP VỤ: XỬ LÝ THÊM NHANH NXB / NGÔN NGỮ KHI CHỌN "+ KHÁC (-1)"]
    private async Task ResolveCustomPublisherAndLanguageAsync(Book data, string? newPublisherName, string? newLanguageName)
    {
        if (data.PublisherId == -1)
        {
            string pubName = ValidationHelper.Required(newPublisherName, "Tên nhà xuất bản mới", 200);
            var existingPub = (await _publisherRepository.ListAsync())
                .FirstOrDefault(x => x.PublisherName.Equals(pubName, StringComparison.OrdinalIgnoreCase));

            if (existingPub != null)
            {
                // Nếu NXB đã từng tồn tại nhưng bị ngừng dùng -> tự kích hoạt lại để tránh trùng tên
                if (!existingPub.IsActive)
                {
                    existingPub.IsActive = true;
                    await _publisherRepository.UpdateAsync(existingPub);
                }
                data.PublisherId = existingPub.PublisherId;
            }
            else
            {
                data.PublisherId = await _publisherRepository.AddAsync(new Publisher
                {
                    PublisherName = pubName,
                    IsActive = true,
                    CreatedAt = DateTime.Now
                });
            }
        }

        if (data.LanguageId == -1)
        {
            string langName = ValidationHelper.Required(newLanguageName, "Tên ngôn ngữ mới", 100);
            var allLangs = (await _languageRepository.ListAsync()).ToList();
            var existingLang = allLangs
                .FirstOrDefault(x => x.LanguageName.Equals(langName, StringComparison.OrdinalIgnoreCase));

            if (existingLang != null)
            {
                if (!existingLang.IsActive)
                {
                    existingLang.IsActive = true;
                    await _languageRepository.UpdateAsync(existingLang);
                }
                data.LanguageId = existingLang.LanguageId;
            }
            else
            {
                // Tự sinh mã ngôn ngữ (LanguageCode) duy nhất từ tên ngôn ngữ
                string baseCode = new string(langName.Where(char.IsLetterOrDigit).Take(4).ToArray()).ToLowerInvariant();
                if (string.IsNullOrEmpty(baseCode)) baseCode = "lang";
                string code = baseCode;
                int suffix = 1;
                while (allLangs.Any(x => x.LanguageCode.Equals(code, StringComparison.OrdinalIgnoreCase)))
                {
                    code = $"{baseCode}{suffix++}";
                }

                data.LanguageId = await _languageRepository.AddAsync(new Language
                {
                    LanguageCode = code,
                    LanguageName = langName,
                    IsActive = true
                });
            }
        }
    }

    // [NGHIỆP VỤ: KIỂM TRA RÀNG BUỘC DỮ LIỆU ĐẦU SÁCH]
    private async Task ValidateAsync(Book data, int? existingPublisherId, int? existingLanguageId)
    {
        if (data == null)
            throw new Exception("Dữ liệu đầu sách không được để trống.");

        data.Title = ValidationHelper.Required(data.Title, "Tên đầu sách", TitleMaxLength);
        data.Subtitle = ValidationHelper.Optional(data.Subtitle, "Phụ đề", SubtitleMaxLength);

        // Kiểm tra định dạng & tính duy nhất của mã ISBN
        data.ISBN = ValidationHelper.Optional(data.ISBN, "Mã ISBN", IsbnMaxLength);
        if (data.ISBN != null)
        {
            if (!Regex.IsMatch(data.ISBN, @"^[0-9Xx\- ]+$"))
                throw new Exception("Mã ISBN chỉ được chứa chữ số, dấu gạch ngang và chữ X.");

            var duplicateBook = await _repository.GetByIsbnAsync(data.ISBN, data.BookId);
            if (duplicateBook != null)
            {
                string statusNote = duplicateBook.IsActive ? "" : " (đầu sách này hiện đang ngừng lưu hành)";
                throw new Exception($"Mã ISBN \"{data.ISBN}\" đã tồn tại ở đầu sách \"{duplicateBook.Title}\"{statusNote}.");
            }
        }

        data.Edition = ValidationHelper.Optional(data.Edition, "Lần xuất bản", EditionMaxLength);
        data.Description = ValidationHelper.Optional(data.Description, "Mô tả", DescriptionMaxLength);
        data.CoverImagePath = ValidationHelper.Optional(data.CoverImagePath, "Đường dẫn ảnh bìa", CoverImagePathMaxLength);

        // Kiểm tra NXB & Ngôn ngữ phải tồn tại và đang hoạt động (trừ trường hợp giữ nguyên giá trị cũ của sách)
        data.PublisherId = data.PublisherId is > 0 ? data.PublisherId : null;
        if (data.PublisherId.HasValue)
        {
            var publisher = await _publisherRepository.GetAsync(data.PublisherId.Value);
            if (publisher == null)
                throw new Exception("Nhà xuất bản không tồn tại.");
            if (!publisher.IsActive && existingPublisherId != data.PublisherId)
                throw new Exception("Nhà xuất bản đã ngưng sử dụng, vui lòng chọn nhà xuất bản khác.");
        }

        data.LanguageId = data.LanguageId is > 0 ? data.LanguageId : null;
        if (data.LanguageId.HasValue)
        {
            var language = await _languageRepository.GetAsync(data.LanguageId.Value);
            if (language == null)
                throw new Exception("Ngôn ngữ không tồn tại.");
            if (!language.IsActive && existingLanguageId != data.LanguageId)
                throw new Exception("Ngôn ngữ đã ngưng sử dụng, vui lòng chọn ngôn ngữ khác.");
        }

        if (data.PublicationYear.HasValue
            && (data.PublicationYear < MinPublicationYear || data.PublicationYear > MaxPublicationYear))
            throw new Exception($"Năm xuất bản phải từ {MinPublicationYear} đến {MaxPublicationYear}.");

        if (data.PageCount.HasValue && data.PageCount <= 0)
            throw new Exception("Số trang phải lớn hơn 0.");
    }
}