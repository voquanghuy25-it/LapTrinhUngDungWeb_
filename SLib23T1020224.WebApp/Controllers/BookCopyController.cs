using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.WebApp.Controllers;

[Authorize]
public class BookCopyController : Controller
{
    private readonly BookCopyService _copyService;
    private readonly BookService _bookService;

    public BookCopyController(BookCopyService copyService, BookService bookService)
    {
        _copyService = copyService;
        _bookService = bookService;
    }

    // [NGHIỆP VỤ: HIỂN THỊ DANH SÁCH BẢN SAO CỦA 1 ĐẦU SÁCH]
    [HttpGet]
    public async Task<IActionResult> Index(int bookId = 0)
    {
        if (bookId <= 0)
            return RedirectToAction("Index", "Book");

        var book = await _bookService.GetAsync(bookId);
        if (book == null)
            return RedirectToAction("Index", "Book");

        var copies = await _copyService.ListByBookIdAsync(bookId);
        ViewBag.Book = book;
        ViewBag.Locations = await _copyService.GetLocationsAsync();
        // Truyền số thứ tự mã vạch tiếp theo xuống View để JS hiển thị xem trước dãy BCxxxxxx
        ViewBag.NextBarcodeNumber = await _copyService.GetNextBarcodeNumberAsync();
        return View(copies);
    }

    // [NGHIỆP VỤ: NHẬN FORM THÊM 1 HOẶC HÀNG LOẠT BẢN SAO]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookCopy model, int quantity = 1)
    {
        var (success, message) = await _copyService.AddCopiesAsync(model, quantity);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction("Index", new { bookId = model.BookId });
    }

    // [NGHIỆP VỤ: NHẬN FORM CẬP NHẬT THÔNG TIN HÀNH CHÍNH BẢN SAO]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(BookCopy model)
    {
        var (success, message) = await _copyService.UpdateInfoAsync(model);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction("Index", new { bookId = model.BookId });
    }

    // [NGHIỆP VỤ: NHẬN FORM ĐỔI TRẠNG THÁI CÓ KIỂM SOÁT (BÁO MẤT / RÚT KHỎI KHO / KHÔI PHỤC)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(int bookCopyId, int bookId, string newStatus, string? reason)
    {
        var (success, message) = await _copyService.ChangeStatusAsync(bookCopyId, newStatus, reason);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction("Index", new { bookId });
    }

    // [NGHIỆP VỤ: NHẬN YÊU CẦU XÓA VẬT LÝ BẢN SAO]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int bookCopyId, int bookId)
    {
        var (success, message) = await _copyService.DeleteAsync(bookCopyId);
        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction("Index", new { bookId });
    }
}