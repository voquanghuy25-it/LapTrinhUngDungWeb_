using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.Entities;
using System.Threading.Tasks;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize]
    public class MemberTypeController(MemberTypeService _memberTypeService) : Controller
    {
        // Giao diện danh sách loại độc giả (có tìm kiếm)
        public async Task<IActionResult> Index(string searchValue = "")
        {
            var model = await _memberTypeService.SearchAsync(searchValue);
            ViewBag.SearchValue = searchValue; // để ô tìm kiếm giữ lại từ khóa
            return View(model);
        }

        // Giao diện để bổ sung loại độc giả mới
        public IActionResult Create()
        {
            ViewBag.Title = "Bổ sung loại độc giả mới";
            var model = new MemberType()
            {
                MemberTypeId = 0,
                IsActive = true,
                MaxActiveLoans = 3,
                LoanPeriodDays = 14,
                MaxRenewals = 0
            };
            return View("Edit", model);
        }

        // Giao diện để nhập thông tin loại độc giả cần sửa
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin loại độc giả";
            var model = await _memberTypeService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }

        // Lưu dữ liệu: MemberTypeId == 0 là bổ sung mới, ngược lại là cập nhật
        public async Task<IActionResult> SaveData(MemberType data)
        {
            try
            {
                ViewBag.Title = data.MemberTypeId == 0 ? "Bổ sung loại độc giả mới" : "Cập nhật thông tin loại độc giả";
                ModelState.Clear(); // Bỏ lỗi mặc định (tiếng Anh) do binding tự sinh, chỉ dùng lỗi tự viết bên dưới

                // Kiểm tra dữ liệu đầu vào
                if (string.IsNullOrWhiteSpace(data.TypeName))
                {
                    ModelState.AddModelError(nameof(data.TypeName), "Tên loại độc giả không được để trống!");
                }
                if (data.MaxActiveLoans < 0)
                {
                    ModelState.AddModelError(nameof(data.MaxActiveLoans), "Số sách được mượn tối đa không được nhỏ hơn 0!");
                }
                if (data.LoanPeriodDays <= 0)
                {
                    ModelState.AddModelError(nameof(data.LoanPeriodDays), "Số ngày mượn phải lớn hơn 0!");
                }
                if (data.MaxRenewals < 0)
                {
                    ModelState.AddModelError(nameof(data.MaxRenewals), "Số lần gia hạn không được nhỏ hơn 0!");
                }

                // Dựa vào giá trị của thuộc tính ModelState.IsValid để xác định dữ liệu đầu vào có hợp lệ hay không
                if (!ModelState.IsValid)
                {
                    return View("Edit", data);
                }

                if (data.MemberTypeId == 0)
                {
                    await _memberTypeService.AddAsync(data);
                }
                else
                {
                    await _memberTypeService.UpdateAsync(data);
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

        // Giao diện xác nhận xóa 1 loại độc giả (GET) và thực hiện xóa (POST)
        public async Task<IActionResult> Delete(int id)
        {
            if (Request.Method == "POST")
            {
                try
                {
                    await _memberTypeService.DeleteAsync(id);
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    // Không xóa được (ví dụ đang được sử dụng): hiện lại trang xác nhận kèm thông báo
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var model = await _memberTypeService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }
    }
}
