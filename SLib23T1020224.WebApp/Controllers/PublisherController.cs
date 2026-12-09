using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.Entities;
using System.Threading.Tasks;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize]
    public class PublisherController(PublisherService _publisherService) : Controller
    {
        public async Task<IActionResult> Index()
        {
            var model = await _publisherService.ListAsync();
            return View(model);
        }

        // Giao diện để bổ sung nhà xuất bản mới
        public IActionResult Create()
        {
            ViewBag.Title = "Bổ sung nhà xuất bản mới";
            var model = new Publisher()
            {
                PublisherId = 0,
                IsActive = true
            };
            return View("Edit", model);
        }

        // Giao diện để nhập thông tin nhà xuất bản cần sửa
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin nhà xuất bản";
            var model = await _publisherService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");
            return View(model);
        }

        public async Task<IActionResult> SaveData(Publisher data)
        {
            try
            {
                ViewBag.Title = data.PublisherId == 0 ? "Bổ sung nhà xuất bản mới" : "Cập nhật thông tin nhà xuất bản";
                ModelState.Clear(); // Bỏ lỗi mặc định (tiếng Anh) do binding tự sinh, chỉ dùng lỗi tự viết bên dưới

                // Kiểm tra dữ liệu đầu vào
                if (string.IsNullOrWhiteSpace(data.PublisherName))
                {
                    ModelState.AddModelError(nameof(data.PublisherName), "Tên nhà xuất bản không được để trống!");
                }

                if (!string.IsNullOrWhiteSpace(data.Email) && !data.Email.Contains('@'))
                {
                    ModelState.AddModelError(nameof(data.Email), "Địa chỉ email không hợp lệ!");
                }

                // Dựa vào giá trị của thuộc tính ModelState.IsValid để xác định dữ liệu đầu vào có hợp lệ hay không
                if (!ModelState.IsValid)
                {
                    return View("Edit", data);
                }

                if (data.PublisherId == 0)
                {
                    await _publisherService.AddAsync(data);
                }
                else
                {
                    await _publisherService.UpdateAsync(data);
                }

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                // Lỗi nghiệp vụ từ tầng Service
                ModelState.AddModelError(string.Empty, ex.Message);
                return View("Edit", data);
            }
        }

        // Giao diện xác nhận xóa 1 nhà xuất bản
        public async Task<IActionResult> Delete(int id)
        {
            if (Request.Method == "POST")
            {
                try
                {
                    await _publisherService.DeleteAsync(id);
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var model = await _publisherService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");
            return View(model);
        }
    }
}