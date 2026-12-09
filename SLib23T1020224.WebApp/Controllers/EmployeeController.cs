using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.WebApp.Controllers
{
    // Chỉ quản trị viên được quản lý nhân viên
    [Authorize(Roles = $"{WebUserRoles.Administrator}")]
    public class EmployeeController(EmployeeService _employeeService) : Controller
    {
        private const int PageSize = 10;

        // Mã nhân viên đang đăng nhập (lấy từ cookie)
        private int CurrentEmployeeId =>
            int.TryParse(User.GetUserData()?.UserId, out int id) ? id : 0;

        // ===================== DANH SÁCH =====================

        // Tìm theo họ tên/email (tương đối), lọc theo vai trò, tình trạng, có phân trang.
        // status: "working" (mặc định - chỉ người đang làm), "resigned" (đã nghỉ), "all" (tất cả)
        public async Task<IActionResult> Index(int page = 1, string? searchValue = "", string? role = "", string? status = "working")
        {
            status = status is "resigned" or "all" ? status : "working";
            bool? isWorking = status switch
            {
                "working" => true,
                "resigned" => false,
                _ => null
            };

            var input = new EmployeeSearchInput()
            {
                Page = page,
                PageSize = PageSize,
                SearchValue = searchValue ?? string.Empty,
                Role = role ?? string.Empty,
                IsWorking = isWorking
            };
            var model = await _employeeService.ListAsync(input);

            ViewBag.SearchValue = input.SearchValue;
            ViewBag.Role = input.Role;
            ViewBag.Status = status;
            LoadRoles();
            return View(model);
        }

        // ===================== BỔ SUNG =====================

        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.Title = "Bổ sung nhân viên mới";
            LoadRoles();
            // Role để trống: bắt buộc người quản lý phải chọn
            return View("Edit", new Employee() { EmployeeId = 0, HireDate = DateTime.Today });
        }

        // saveAction: "saveAndNew" -> lưu rồi nhập nhân viên tiếp; ngược lại -> lưu rồi mở trang cập nhật
        [HttpPost]
        public async Task<IActionResult> Create(Employee data, string? newPassword, string? confirmPassword, string? saveAction)
        {
            try
            {
                ViewBag.Title = "Bổ sung nhân viên mới";
                ModelState.Clear();
                data.EmployeeId = 0;

                ValidateProfileInput(data);
                if (string.IsNullOrWhiteSpace(data.Role))
                    ModelState.AddModelError(nameof(data.Role), "Vui lòng chọn vai trò!");

                if (string.IsNullOrEmpty(newPassword))
                    ModelState.AddModelError("newPassword", "Mật khẩu không được để trống!");
                else if (newPassword.Length < 6)
                    ModelState.AddModelError("newPassword", "Mật khẩu phải có ít nhất 6 ký tự!");
                else if (newPassword != confirmPassword)
                    ModelState.AddModelError("confirmPassword", "Nhập lại mật khẩu chưa khớp!");

                if (!ModelState.IsValid)
                {
                    LoadRoles();
                    return View("Edit", data);
                }

                int id = await _employeeService.AddAsync(data, newPassword);

                if (saveAction == "saveAndNew")
                {
                    TempData["Success"] = $"Đã tạo tài khoản cho nhân viên {FullName(data)}. Bạn có thể nhập nhân viên tiếp theo.";
                    return RedirectToAction("Create");
                }

                TempData["Success"] = $"Đã tạo tài khoản cho nhân viên {FullName(data)}.";
                return RedirectToAction("Edit", new { id });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                LoadRoles();
                return View("Edit", data);
            }
        }

        // ===================== CẬP NHẬT =====================

        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin nhân viên";
            if (id <= 0)
                return RedirectToAction("Index");

            var model = await _employeeService.GetAsync(id);
            if (model == null)
            {
                TempData["Error"] = "Nhân viên không tồn tại.";
                return RedirectToAction("Index");
            }

            LoadRoles();
            return View(model);
        }

        // Lưu hồ sơ (không gồm vai trò, tình trạng, mật khẩu)
        [HttpPost]
        public async Task<IActionResult> Edit(Employee data)
        {
            try
            {
                ViewBag.Title = "Cập nhật thông tin nhân viên";
                ModelState.Clear();

                ValidateProfileInput(data);
                if (!ModelState.IsValid)
                {
                    await RestoreReadOnlyFieldsAsync(data);
                    LoadRoles();
                    return View("Edit", data);
                }

                await _employeeService.UpdateAsync(data);
                TempData["Success"] = "Đã cập nhật thông tin nhân viên.";
                return RedirectToAction("Edit", new { id = data.EmployeeId });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                try { await RestoreReadOnlyFieldsAsync(data); } catch { }
                LoadRoles();
                return View("Edit", data);
            }
        }

        // Đổi vai trò (thao tác riêng, có chặn tự hạ quyền / hạ quyền admin cuối cùng)
        [HttpPost]
        public async Task<IActionResult> ChangeRole(int id, string? role)
        {
            try
            {
                await _employeeService.SetRoleAsync(id, role, CurrentEmployeeId);
                TempData["Success"] = "Đã đổi vai trò của nhân viên. Thay đổi có hiệu lực ở lần đăng nhập tiếp theo của họ.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction("Edit", new { id });
        }

        // ===================== KHÓA / MỞ KHÓA =====================

        // Khóa tài khoản = cho nghỉ việc (IsWorking = false)
        [HttpPost]
        public async Task<IActionResult> Lock(int id, string? returnUrl)
        {
            try
            {
                await _employeeService.SetWorkingStatusAsync(id, false, CurrentEmployeeId);
                TempData["Success"] = "Đã khóa tài khoản nhân viên (cho nghỉ việc).";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectBack(returnUrl);
        }

        // Mở khóa = cho làm việc lại (IsWorking = true)
        [HttpPost]
        public async Task<IActionResult> Unlock(int id, string? returnUrl)
        {
            try
            {
                await _employeeService.SetWorkingStatusAsync(id, true, CurrentEmployeeId);
                TempData["Success"] = "Đã mở khóa tài khoản nhân viên.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectBack(returnUrl);
        }

        // ===================== XÓA =====================

        // GET: giao diện xác nhận xóa; POST: thực hiện xóa
        public async Task<IActionResult> Delete(int id)
        {
            ViewBag.Title = "Xóa nhân viên";
            if (id <= 0)
                return RedirectToAction("Index");

            if (Request.Method == "POST")
            {
                try
                {
                    await _employeeService.DeleteAsync(id, CurrentEmployeeId);
                    TempData["Success"] = "Đã xóa nhân viên.";
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    // Không xóa được (đã có phiếu mượn, tự xóa mình...): hiện lỗi ngay trên trang xác nhận
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var model = await _employeeService.GetAsync(id);
            if (model == null)
            {
                TempData["Error"] = "Nhân viên không tồn tại.";
                return RedirectToAction("Index");
            }

            ViewBag.LoanCount = await _employeeService.CountLoansAsync(id);
            return View(model);
        }

        // ===================== HÀM HỖ TRỢ =====================

        private IActionResult RedirectBack(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Index");
        }

        private static string FullName(Employee e) => $"{e.LastName} {e.FirstName}".Trim();

        // Kiểm tra nhanh các trường bắt buộc ở tầng giao diện (các quy tắc còn lại do Service kiểm tra)
        private void ValidateProfileInput(Employee data)
        {
            if (string.IsNullOrWhiteSpace(data.LastName))
                ModelState.AddModelError(nameof(data.LastName), "Họ không được để trống!");
            if (string.IsNullOrWhiteSpace(data.FirstName))
                ModelState.AddModelError(nameof(data.FirstName), "Tên đệm và tên không được để trống!");
            if (string.IsNullOrWhiteSpace(data.Email))
                ModelState.AddModelError(nameof(data.Email), "Email không được để trống!");
        }

        // Form sửa không gửi vai trò và tình trạng: nạp lại từ CSDL để hiển thị khi phải vẽ lại form
        private async Task RestoreReadOnlyFieldsAsync(Employee data)
        {
            var existing = await _employeeService.GetAsync(data.EmployeeId);
            if (existing != null)
            {
                data.Role = existing.Role;
                data.IsWorking = existing.IsWorking;
            }
        }

        // Danh sách vai trò cho các ô chọn
        private void LoadRoles()
        {
            ViewBag.Roles = new List<SelectListItem>
            {
                new SelectListItem(WebUserRoles.GetDisplayName(WebUserRoles.Administrator), WebUserRoles.Administrator),
                new SelectListItem(WebUserRoles.GetDisplayName(WebUserRoles.Employee), WebUserRoles.Employee)
            };
        }
    }
}