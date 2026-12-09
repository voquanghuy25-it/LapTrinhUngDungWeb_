using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.Entities;
using System.Threading.Tasks;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize]
    public class CategoryController(CategoryService _categoryService) : Controller
    {
        // Giao diện danh sách thể loại (có tìm kiếm)
        public async Task<IActionResult> Index(string searchValue = "")
        {
            var model = await _categoryService.SearchAsync(searchValue);
            ViewBag.SearchValue = searchValue; // để ô tìm kiếm giữ lại từ khóa

            // Tên thể loại cha để hiển thị trong bảng (lấy từ toàn bộ danh sách, kể cả khi đang tìm kiếm)
            var all = await _categoryService.ListAsync();
            ViewBag.CategoryNames = all.ToDictionary(c => c.CategoryId, c => c.CategoryName);

            return View(model);
        }

        // Giao diện để bổ sung thể loại mới
        public async Task<IActionResult> Create()
        {
            ViewBag.Title = "Bổ sung thể loại mới";
            await LoadParentsAsync(0);
            var model = new Category()
            {
                CategoryId = 0,
                IsActive = true
            };
            return View("Edit", model);
        }

        // Giao diện để nhập thông tin thể loại cần sửa
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin thể loại";
            var model = await _categoryService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            await LoadParentsAsync(model.CategoryId);
            return View(model);
        }

        // Lưu dữ liệu: CategoryId == 0 là bổ sung mới, ngược lại là cập nhật
        public async Task<IActionResult> SaveData(Category data)
        {
            try
            {
                ViewBag.Title = data.CategoryId == 0 ? "Bổ sung thể loại mới" : "Cập nhật thông tin thể loại";
                ModelState.Clear(); // Bỏ lỗi mặc định (tiếng Anh) do binding tự sinh, chỉ dùng lỗi tự viết bên dưới

                // Kiểm tra dữ liệu đầu vào
                if (string.IsNullOrWhiteSpace(data.CategoryName))
                {
                    ModelState.AddModelError(nameof(data.CategoryName), "Tên thể loại không được để trống!");
                }

                // Dựa vào giá trị của thuộc tính ModelState.IsValid để xác định dữ liệu đầu vào có hợp lệ hay không
                if (!ModelState.IsValid)
                {
                    await LoadParentsAsync(data.CategoryId);
                    return View("Edit", data);
                }

                if (data.CategoryId == 0)
                {
                    await _categoryService.AddAsync(data);
                }
                else
                {
                    await _categoryService.UpdateAsync(data);
                }

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                // Lỗi nghiệp vụ từ tầng Service (trùng mã, sai định dạng...)
                ModelState.AddModelError(string.Empty, ex.Message);
                await LoadParentsAsync(data.CategoryId);
                return View("Edit", data);
            }
        }

        // Giao diện xác nhận xóa 1 thể loại (GET) và thực hiện xóa (POST)
        public async Task<IActionResult> Delete(int id)
        {
            if (Request.Method == "POST")
            {
                try
                {
                    await _categoryService.DeleteAsync(id);
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    // Không xóa được (ví dụ đang được sử dụng): hiện lại trang xác nhận kèm thông báo
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var model = await _categoryService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            if (model.ParentCategoryId.HasValue)
            {
                var parent = await _categoryService.GetAsync(model.ParentCategoryId.Value);
                ViewBag.ParentName = parent?.CategoryName;
            }

            return View(model);
        }

        // Nạp danh sách thể loại cha cho ô chọn (loại trừ chính thể loại đang sửa và các thể loại con/cháu của nó)
        private async Task LoadParentsAsync(int excludeId)
        {
            var all = (await _categoryService.ListAsync()).ToList();

            var excluded = new HashSet<int>();
            if (excludeId > 0)
            {
                excluded.Add(excludeId);
                bool added;
                do
                {
                    added = false;
                    foreach (var c in all)
                    {
                        if (c.ParentCategoryId.HasValue && excluded.Contains(c.ParentCategoryId.Value) && excluded.Add(c.CategoryId))
                            added = true;
                    }
                } while (added);
            }

            ViewBag.ParentCategories = all
                .Where(c => !excluded.Contains(c.CategoryId))
                .OrderBy(c => c.CategoryName)
                .Select(c => new SelectListItem(c.CategoryName, c.CategoryId.ToString()))
                .ToList();
        }
    }
}
