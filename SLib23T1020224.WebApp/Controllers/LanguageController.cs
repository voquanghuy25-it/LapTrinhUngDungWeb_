using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.Entities;
using System.Threading.Tasks;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize]
    public class LanguageController(LanguageService _languageService) : Controller
    {
        // Giao diện danh sách ngôn ngữ (có tìm kiếm)
        public async Task<IActionResult> Index(string searchValue = "")
        {
            var model = await _languageService.SearchAsync(searchValue);
            ViewBag.SearchValue = searchValue; // để ô tìm kiếm giữ lại từ khóa
            return View(model);
        }

        // Giao diện để bổ sung ngôn ngữ mới
        public IActionResult Create()
        {
            ViewBag.Title = "Bổ sung ngôn ngữ mới";
            var model = new Language()
            {
                LanguageId = 0,
                IsActive = true
            };
            return View("Edit", model);
        }

        // Giao diện để nhập thông tin ngôn ngữ cần sửa
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin ngôn ngữ";
            var model = await _languageService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }

        // Lưu dữ liệu: LanguageId == 0 là bổ sung mới, ngược lại là cập nhật
        public async Task<IActionResult> SaveData(Language data)
        {
            try
            {
                ViewBag.Title = data.LanguageId == 0 ? "Bổ sung ngôn ngữ mới" : "Cập nhật thông tin ngôn ngữ";
                ModelState.Clear(); // Bỏ lỗi mặc định (tiếng Anh) do binding tự sinh, chỉ dùng lỗi tự viết bên dưới

                // Kiểm tra dữ liệu đầu vào
                if (string.IsNullOrWhiteSpace(data.LanguageCode))
                {
                    ModelState.AddModelError(nameof(data.LanguageCode), "Mã ngôn ngữ không được để trống!");
                }
                if (string.IsNullOrWhiteSpace(data.LanguageName))
                {
                    ModelState.AddModelError(nameof(data.LanguageName), "Tên ngôn ngữ không được để trống!");
                }

                // Dựa vào giá trị của thuộc tính ModelState.IsValid để xác định dữ liệu đầu vào có hợp lệ hay không
                if (!ModelState.IsValid)
                {
                    return View("Edit", data);
                }

                if (data.LanguageId == 0)
                {
                    await _languageService.AddAsync(data);
                }
                else
                {
                    await _languageService.UpdateAsync(data);
                }

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                // Lỗi nghiệp vụ từ tầng Service (trùng mã, sai định dạng...)
                ModelState.AddModelError(string.Empty, ex.Message);
                return View("Edit", data);
            }
        }

        // Giao diện xác nhận xóa 1 ngôn ngữ (GET) và thực hiện xóa (POST)
        public async Task<IActionResult> Delete(int id)
        {
            if (Request.Method == "POST")
            {
                try
                {
                    await _languageService.DeleteAsync(id);
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    // Không xóa được (ví dụ đang được sử dụng): hiện lại trang xác nhận kèm thông báo
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var model = await _languageService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }
    }
}
