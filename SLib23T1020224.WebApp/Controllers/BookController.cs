using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize] // Bắt buộc đăng nhập mới được thao tác quản lý đầu sách
    public class BookController(BookService _bookService,
                                BookCopyService _bookCopyService,
                                AuthorService _authorService,
                                CategoryService _categoryService,
                                PublisherService _publisherService,
                                LanguageService _languageService,
                                IWebHostEnvironment _env) : Controller
    {
        private const int PageSize = 10;
        private const long MaxCoverSize = 2 * 1024 * 1024; // Giới hạn ảnh bìa tối đa 2 MB
        private const string CoverFolder = "/images/books/";
        private static readonly string[] CoverExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

        // [NGHIỆP VỤ: HIỂN THỊ DANH SÁCH ĐẦU SÁCH & BỘ LỌC TỒN KHO]
        public async Task<IActionResult> Index(int page = 1, string? searchValue = "", int categoryId = 0,
                                                       int publisherId = 0, int languageId = 0, string? stockStatus = "")
        {
            var input = new BookSearchInput()
            {
                Page = page,
                PageSize = PageSize,
                SearchValue = searchValue ?? string.Empty,
                CategoryId = categoryId,
                PublisherId = publisherId,
                LanguageId = languageId,
                StockStatus = stockStatus ?? string.Empty
            };
            var model = await _bookService.ListAsync(input);

            // Lưu lại giá trị lọc để giữ nguyên trạng thái trên form sau khi tìm kiếm
            ViewBag.SearchValue = input.SearchValue;
            ViewBag.CategoryId = input.CategoryId;
            ViewBag.PublisherId = input.PublisherId;
            ViewBag.LanguageId = input.LanguageId;
            ViewBag.StockStatus = input.StockStatus;

            ViewBag.Categories = (await _categoryService.ListAsync())
                .OrderBy(x => x.CategoryName)
                .Select(x => new SelectListItem(x.CategoryName, x.CategoryId.ToString())).ToList();
            await LoadPublishersAndLanguagesAsync(null, null, includeInactive: true);
            return View(model);
        }

        // [NGHIỆP VỤ: XEM CHI TIẾT ĐẦU SÁCH (CHỈ ĐỌC)]
        // Nạp đồng thời 3 nguồn dữ liệu: Thông tin đầu sách + Danh sách bản sao + 10 lượt mượn gần nhất
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            if (id <= 0)
                return RedirectToAction("Index");

            var model = await _bookService.GetAsync(id);
            if (model == null)
            {
                TempData["Error"] = "Đầu sách không tồn tại.";
                return RedirectToAction("Index");
            }

            ViewBag.Copies = await _bookCopyService.ListByBookIdAsync(id);
            ViewBag.RecentLoans = await _bookService.GetRecentLoansAsync(id, 10);
            return View(model);
        }

        // [NGHIỆP VỤ: MỞ FORM THÊM MỚI ĐẦU SÁCH]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Title = "Bổ sung đầu sách mới";
            await LoadPublishersAndLanguagesAsync(null, null, includeInactive: false);
            return View(new BookDTO() { BookId = 0 });
        }

        // [NGHIỆP VỤ: LƯU ĐẦU SÁCH MỚI]
        // Hỗ trợ 2 nút bấm: "Lưu và tiếp tục cập nhật" (sang Edit) hoặc "Lưu và nhập sách mới" (quay lại Create)
        [HttpPost]
        public async Task<IActionResult> Create(BookDTO data, string? newPublisherName, string? newLanguageName, string? saveAction)
        {
            try
            {
                ViewBag.Title = "Bổ sung đầu sách mới";
                ModelState.Clear();

                ValidateBasicInfo(data, newPublisherName, newLanguageName);
                if (!ModelState.IsValid)
                {
                    await LoadPublishersAndLanguagesAsync(data.PublisherId, data.LanguageId, includeInactive: false);
                    return View(data);
                }

                int id = await _bookService.AddAsync(data, newPublisherName, newLanguageName);

                if (saveAction == "saveAndEdit")
                {
                    TempData["Success"] = "Đã lưu đầu sách. Hãy nhập tiếp các thông tin còn thiếu.";
                    return RedirectToAction("Edit", new { id });
                }

                TempData["Success"] = $"Đã bổ sung đầu sách \"{data.Title}\". Bạn có thể nhập đầu sách tiếp theo.";
                return RedirectToAction("Create");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                try { await LoadPublishersAndLanguagesAsync(data.PublisherId, data.LanguageId, includeInactive: false); } catch { }
                return View(data);
            }
        }

        // [NGHIỆP VỤ: MỞ TRANG CẬP NHẬT ĐẦU SÁCH (3 TAB: THÔNG TIN, TÁC GIẢ, PHÂN LOẠI)]
        public async Task<IActionResult> Edit(int id, string? authorSearch = "")
        {
            if (id <= 0)
                return RedirectToAction("Index");

            var model = await _bookService.GetAsync(id);
            if (model == null || !model.IsActive)
            {
                TempData["Error"] = "Đầu sách không tồn tại hoặc đã ngừng lưu hành.";
                return RedirectToAction("Index");
            }

            await PrepareEditAsync(model, authorSearch);
            return View(model);
        }

        // [NGHIỆP VỤ: LƯU THÔNG TIN CHI TIẾT & UPLOAD ẢNH BÌA SÁCH (TAB 1)]
        [HttpPost]
        public async Task<IActionResult> SaveInfo(BookDTO data, IFormFile? coverFile, string? newPublisherName, string? newLanguageName)
        {
            string? newCover = null;
            try
            {
                ModelState.Clear();
                ValidateBasicInfo(data, newPublisherName, newLanguageName);
                if (coverFile != null && coverFile.Length > 0)
                {
                    string ext = Path.GetExtension(coverFile.FileName).ToLowerInvariant();
                    if (!CoverExtensions.Contains(ext))
                        ModelState.AddModelError("coverFile", "Ảnh bìa chỉ chấp nhận file .jpg, .jpeg, .png, .webp!");
                    else if (coverFile.Length > MaxCoverSize)
                        ModelState.AddModelError("coverFile", "Ảnh bìa không được lớn hơn 2 MB!");
                }
                if (!ModelState.IsValid)
                {
                    await PrepareEditAsync(data);
                    return View("Edit", data);
                }

                var existing = await _bookService.GetAsync(data.BookId);
                if (existing == null)
                    throw new Exception("Đầu sách không tồn tại.");
                string? oldCover = existing.CoverImagePath;
                data.CoverImagePath = oldCover;

                // Nếu có chọn ảnh mới: lưu file mới -> cập nhật DB -> xóa file ảnh cũ cho sạch ổ đĩa
                if (coverFile != null && coverFile.Length > 0)
                {
                    newCover = await SaveCoverAsync(coverFile);
                    data.CoverImagePath = newCover;
                }

                await _bookService.UpdateAsync(data, newPublisherName, newLanguageName);

                if (newCover != null)
                    DeleteCover(oldCover);

                TempData["Success"] = "Đã cập nhật thông tin đầu sách.";
                return RedirectToAction("Edit", new { id = data.BookId });
            }
            catch (Exception ex)
            {
                // Nếu lưu DB thất bại, xóa file ảnh mới vừa upload để tránh file rác
                DeleteCover(newCover);
                ModelState.AddModelError(string.Empty, ex.Message);
                try { await PrepareEditAsync(data); } catch { }
                return View("Edit", data);
            }
        }

        // [NGHIỆP VỤ: GÁN TÁC GIẢ CHO ĐẦU SÁCH (TAB 2)]
        [HttpPost]
        public async Task<IActionResult> AddAuthor(int bookId, int authorId)
        {
            try
            {
                var currentIds = (await _bookService.GetAuthorsAsync(bookId)).Select(x => x.AuthorId).ToList();
                if (!currentIds.Contains(authorId))
                {
                    currentIds.Add(authorId);
                    await _bookService.SaveAuthorsAsync(bookId, currentIds);
                }
                TempData["Success"] = "Đã thêm tác giả vào đầu sách.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return Redirect($"~/Book/Edit/{bookId}?tab=authors");
        }

        // [NGHIỆP VỤ: GỠ TÁC GIẢ KHỎI ĐẦU SÁCH (TAB 2)]
        [HttpPost]
        public async Task<IActionResult> RemoveAuthor(int bookId, int authorId)
        {
            try
            {
                var currentIds = (await _bookService.GetAuthorsAsync(bookId))
                    .Select(x => x.AuthorId)
                    .Where(x => x != authorId)
                    .ToList();
                await _bookService.SaveAuthorsAsync(bookId, currentIds);
                TempData["Success"] = "Đã gỡ tác giả khỏi đầu sách.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return Redirect($"~/Book/Edit/{bookId}?tab=authors");
        }

        // [NGHIỆP VỤ: THÊM NHANH TÁC GIẢ MỚI VÀO DANH MỤC (TAB 2)]
        [HttpPost]
        public async Task<IActionResult> QuickAddAuthor(int bookId, string? authorName)
        {
            try
            {
                var author = new Author() { AuthorName = authorName ?? string.Empty, IsActive = true };
                await _authorService.AddAsync(author);
                TempData["Success"] = $"Đã thêm tác giả \"{author.AuthorName}\" vào hệ thống.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return Redirect($"~/Book/Edit/{bookId}?tab=authors");
        }

        // [NGHIỆP VỤ: GÁN PHÂN LOẠI CHO ĐẦU SÁCH (TAB 3)]
        [HttpPost]
        public async Task<IActionResult> AddCategory(int bookId, int categoryId)
        {
            try
            {
                var currentIds = (await _bookService.GetCategoriesAsync(bookId)).Select(x => x.CategoryId).ToList();
                if (!currentIds.Contains(categoryId))
                {
                    currentIds.Add(categoryId);
                    await _bookService.SaveCategoriesAsync(bookId, currentIds);
                }
                TempData["Success"] = "Đã gán phân loại cho đầu sách.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return Redirect($"~/Book/Edit/{bookId}?tab=categories");
        }

        // [NGHIỆP VỤ: GỠ PHÂN LOẠI KHỎI ĐẦU SÁCH (TAB 3)]
        [HttpPost]
        public async Task<IActionResult> RemoveCategory(int bookId, int categoryId)
        {
            try
            {
                var currentIds = (await _bookService.GetCategoriesAsync(bookId))
                    .Select(x => x.CategoryId)
                    .Where(x => x != categoryId)
                    .ToList();
                await _bookService.SaveCategoriesAsync(bookId, currentIds);
                TempData["Success"] = "Đã gỡ phân loại khỏi đầu sách.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return Redirect($"~/Book/Edit/{bookId}?tab=categories");
        }

        // [NGHIỆP VỤ: XÓA MỀM ĐẦU SÁCH (GET HIỂN THỊ XÁC NHẬN, POST THỰC THI XÓA)]
        public async Task<IActionResult> Delete(int id)
        {
            if (id <= 0)
                return RedirectToAction("Index");

            if (Request.Method == "POST")
            {
                try
                {
                    await _bookService.DeleteAsync(id);
                    TempData["Success"] = "Đã xóa đầu sách (ngừng lưu hành).";
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var model = await _bookService.GetAsync(id);
            if (model == null || !model.IsActive)
                return RedirectToAction("Index");

            return View(model);
        }

        // ===================== HÀM HỖ TRỢ NỘI BỘ =====================

        private void ValidateBasicInfo(BookDTO data, string? newPublisherName, string? newLanguageName)
        {
            if (string.IsNullOrWhiteSpace(data.Title))
                ModelState.AddModelError(nameof(data.Title), "Tên đầu sách không được để trống!");
            if (data.PublisherId == -1 && string.IsNullOrWhiteSpace(newPublisherName))
                ModelState.AddModelError(string.Empty, "Vui lòng nhập tên nhà xuất bản mới khi chọn mục Khác!");
            if (data.LanguageId == -1 && string.IsNullOrWhiteSpace(newLanguageName))
                ModelState.AddModelError(string.Empty, "Vui lòng nhập tên ngôn ngữ mới khi chọn mục Khác!");
            if (data.PublicationYear.HasValue && (data.PublicationYear < 1000 || data.PublicationYear > 9999))
                ModelState.AddModelError(nameof(data.PublicationYear), "Năm xuất bản phải từ 1000 đến 9999!");
            if (data.PageCount.HasValue && data.PageCount <= 0)
                ModelState.AddModelError(nameof(data.PageCount), "Số trang phải lớn hơn 0!");
        }

        private async Task PrepareEditAsync(BookDTO data, string? authorSearch = "")
        {
            ViewBag.Title = "Cập nhật thông tin đầu sách";
            await LoadPublishersAndLanguagesAsync(data.PublisherId, data.LanguageId, includeInactive: false);

            var existing = await _bookService.GetAsync(data.BookId);
            if (existing != null)
            {
                data.CoverImagePath = existing.CoverImagePath;
                data.TotalCopies = existing.TotalCopies;
                data.AvailableCopies = existing.AvailableCopies;
            }

            var assignedAuthors = (await _bookService.GetAuthorsAsync(data.BookId)).ToList();
            var assignedAuthorIds = assignedAuthors.Select(x => x.AuthorId).ToHashSet();
            ViewBag.AssignedAuthors = assignedAuthors;

            string key = (authorSearch ?? string.Empty).Trim();
            ViewBag.AvailableAuthors = (await _authorService.ListAsync())
                .Where(x => x.IsActive && !assignedAuthorIds.Contains(x.AuthorId)
                            && (string.IsNullOrEmpty(key) || x.AuthorName.Contains(key, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(x => x.AuthorName).ToList();

            var assignedCategories = (await _bookService.GetCategoriesAsync(data.BookId)).ToList();
            var assignedCategoryIds = assignedCategories.Select(x => x.CategoryId).ToHashSet();
            ViewBag.AssignedCategories = assignedCategories;
            ViewBag.AvailableCategories = (await _categoryService.ListAsync())
                .Where(x => x.IsActive && !assignedCategoryIds.Contains(x.CategoryId))
                .OrderBy(x => x.CategoryName).ToList();
        }

        private async Task LoadPublishersAndLanguagesAsync(int? currentPublisherId, int? currentLanguageId, bool includeInactive)
        {
            ViewBag.Publishers = (await _publisherService.ListAsync())
                .Where(x => includeInactive || x.IsActive || x.PublisherId == currentPublisherId)
                .OrderBy(x => x.PublisherName)
                .Select(x => new SelectListItem(x.PublisherName, x.PublisherId.ToString())).ToList();

            ViewBag.Languages = (await _languageService.ListAsync())
                .Where(x => includeInactive || x.IsActive || x.LanguageId == currentLanguageId)
                .OrderBy(x => x.LanguageName)
                .Select(x => new SelectListItem(x.LanguageName, x.LanguageId.ToString())).ToList();
        }

        private async Task<string> SaveCoverAsync(IFormFile file)
        {
            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            string folder = Path.Combine(_env.WebRootPath, "images", "books");
            Directory.CreateDirectory(folder);

            string fileName = $"{Guid.NewGuid():N}{ext}";
            using (var stream = new FileStream(Path.Combine(folder, fileName), FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }
            return CoverFolder + fileName;
        }

        private void DeleteCover(string? path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !path.StartsWith(CoverFolder) || path.Contains(".."))
                    return;
                string full = Path.Combine(_env.WebRootPath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (System.IO.File.Exists(full))
                    System.IO.File.Delete(full);
            }
            catch { }
        }
    }
}