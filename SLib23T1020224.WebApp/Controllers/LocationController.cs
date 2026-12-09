using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.Entities;
using System.Threading.Tasks;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize]
    public class LocationController(LocationService _locationService) : Controller
    {
        // Giao diện danh sách vị trí lưu trữ (có tìm kiếm)
        public async Task<IActionResult> Index(string searchValue = "")
        {
            var model = await _locationService.SearchAsync(searchValue);
            ViewBag.SearchValue = searchValue; // để ô tìm kiếm giữ lại từ khóa
            return View(model);
        }

        // Giao diện để bổ sung vị trí lưu trữ mới
        public IActionResult Create()
        {
            ViewBag.Title = "Bổ sung vị trí lưu trữ mới";
            var model = new Location()
            {
                LocationId = 0,
                IsActive = true
            };
            return View("Edit", model);
        }

        // Giao diện để nhập thông tin vị trí lưu trữ cần sửa
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin vị trí lưu trữ";
            var model = await _locationService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }

        // Lưu dữ liệu: LocationId == 0 là bổ sung mới, ngược lại là cập nhật
        public async Task<IActionResult> SaveData(Location data)
        {
            try
            {
                ViewBag.Title = data.LocationId == 0 ? "Bổ sung vị trí lưu trữ mới" : "Cập nhật thông tin vị trí lưu trữ";
                ModelState.Clear(); // Bỏ lỗi mặc định (tiếng Anh) do binding tự sinh, chỉ dùng lỗi tự viết bên dưới

                // Kiểm tra dữ liệu đầu vào
                if (string.IsNullOrWhiteSpace(data.LocationCode))
                {
                    ModelState.AddModelError(nameof(data.LocationCode), "Mã vị trí không được để trống!");
                }
                if (string.IsNullOrWhiteSpace(data.LocationName))
                {
                    ModelState.AddModelError(nameof(data.LocationName), "Tên vị trí không được để trống!");
                }

                // Dựa vào giá trị của thuộc tính ModelState.IsValid để xác định dữ liệu đầu vào có hợp lệ hay không
                if (!ModelState.IsValid)
                {
                    return View("Edit", data);
                }

                if (data.LocationId == 0)
                {
                    await _locationService.AddAsync(data);
                }
                else
                {
                    await _locationService.UpdateAsync(data);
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

        // Giao diện xác nhận xóa 1 vị trí lưu trữ (GET) và thực hiện xóa (POST)
        public async Task<IActionResult> Delete(int id)
        {
            if (Request.Method == "POST")
            {
                try
                {
                    await _locationService.DeleteAsync(id);
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    // Không xóa được (ví dụ đang được sử dụng): hiện lại trang xác nhận kèm thông báo
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var model = await _locationService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }
    }
}
