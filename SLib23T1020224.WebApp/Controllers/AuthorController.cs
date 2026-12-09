using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.Entities;
using System.Threading.Tasks;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize]
    public class AuthorController(AuthorService _authorService) : Controller
    {



        public async Task<IActionResult> Index()
        {
            var model = await _authorService.ListAsync(); //hàm bất đồng bộ (hàm nào có cái Task là hàm bất đồng bộ)
            return View(model); //Dữ liệu gửi về cho view thì cứ đặt là "model" (thay model bằng tên khác cx đc)
        }
        //Giao diện để bổ sung các tác giả
        public IActionResult Create()
        {
            ViewBag.Title = "Bổ sung tác giả mới";
            var model = new Author()
            {
                AuthorId = 0,
                IsActive = true
            };
            return View("Edit", model);
        }

        // Giao diển để nhập các tác giả cần sửa
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin tác giả";
            var model = await _authorService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }

        public async Task<IActionResult> SaveData(Author data)
        {
            try
            {
                ViewBag.Title = data.AuthorId == 0 ? "Bổ sung tác giả mới" : "Cập nhật thông tin tác giả";

                ModelState.Clear(); //Bỏ lỗi mặc định (tiếng Anh) do binding tự sinh, chỉ dùng lỗi tự viết bên dưới

                //Kiểm tra dữ liệu đầu vào
                if (string.IsNullOrWhiteSpace(data.AuthorName))
                {
                    ModelState.AddModelError(nameof(data.AuthorName), "Tên tác giả không được để trống!");
                }
                if (data.BirthDate.HasValue)
                {
                    if (data.BirthDate.Value >= DateTime.Today)
                    {
                        ModelState.AddModelError(nameof(data.BirthDate), "Phải sinh trước hôm nay!");
                    }
                }

                // Dựa vào giá trị của  thuộc tính ModelState.IsValid để xác định dữ liệu đầu vào có hợp lệ hay không
                if (!ModelState.IsValid)
                {
                    return View("Edit", data);
                }

                if (data.AuthorId == 0)
                {
                    await _authorService.AddAsync(data);
                }
                else
                {
                    await _authorService.UpdateAsync(data);
                }
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                //Lỗi nghiệp vụ từ tầng Service (trùng tên, ngày mất trước ngày sinh...)
                ModelState.AddModelError(string.Empty, ex.Message);
                return View("Edit", data);
            }
        }

        //Giao diện xác nhận xóa 1 tac giả
        public async Task<IActionResult> Delete(int id)
        {
            if (Request.Method == "POST")
            {
                await _authorService.DeleteAsync(id);
                return RedirectToAction("Index");
            }
            var model = await _authorService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }
    }
}