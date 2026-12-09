using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SLib23T1020224.BusinessLayer;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize]
    public class AccountController : Controller
    {
        private readonly EmployeeService _employeeService;

        public AccountController(EmployeeService employeeService)
        {
            _employeeService = employeeService;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Index", "Home");
            }
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password, string? returnUrl = null)
        {
            try
            {
                ViewBag.Email = email;
                ViewBag.ReturnUrl = returnUrl;

                if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                {
                    ModelState.AddModelError("Error", "Vui lòng nhập đầy đủ email và mật khẩu.");
                    return View();
                }

                // Gọi xuống EmployeeService để kiểm tra đăng nhập trong SQL Server
                var employee = await _employeeService.AuthenticateAsync(email, password);
                if (employee == null)
                {
                    ModelState.AddModelError("Error", "Email hoặc mật khẩu không chính xác, hoặc tài khoản đã bị khóa.");
                    return View();
                }

                // Tạo WebUserData từ dữ liệu nhân viên thật
                var userData = new WebUserData()
                {
                    UserId = employee.EmployeeId.ToString(),
                    UserName = employee.Email,
                    DisplayName = $"{employee.LastName} {employee.FirstName}".Trim(),
                    Email = employee.Email,
                    // Lấy đúng role từ DB (đã chuẩn hóa chữ thường "admin" / "employee")
                    Roles = new List<string>() { employee.Role.Trim().ToLowerInvariant() }
                };

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    userData.CreatePrincipal()
                );

                // Quay lại trang người dùng định truy cập trước đó (nếu hợp lệ)
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                return RedirectToAction("Index", "Home");
            }
            catch (Exception)
            {
                ModelState.AddModelError("Error", "Hệ thống đang gặp sự cố, vui lòng thử lại sau.");
                return View();
            }
        }

        [HttpGet]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        // Giao diện đổi mật khẩu cá nhân (mọi nhân viên đã đăng nhập đều dùng được)
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string? oldPassword, string? newPassword, string? confirmPassword)
        {
            try
            {
                if (string.IsNullOrEmpty(oldPassword))
                    ModelState.AddModelError("oldPassword", "Vui lòng nhập mật khẩu hiện tại!");
                if (string.IsNullOrEmpty(newPassword))
                    ModelState.AddModelError("newPassword", "Vui lòng nhập mật khẩu mới!");
                else if (newPassword.Length < 6)
                    ModelState.AddModelError("newPassword", "Mật khẩu mới phải có ít nhất 6 ký tự!");
                else if (newPassword != confirmPassword)
                    ModelState.AddModelError("confirmPassword", "Nhập lại mật khẩu mới chưa khớp!");

                if (!ModelState.IsValid)
                    return View();

                // Chỉ đổi mật khẩu của chính người đang đăng nhập (lấy mã từ cookie, không nhận từ form)
                if (!int.TryParse(User.GetUserData()?.UserId, out int employeeId))
                    return RedirectToAction("Login");

                await _employeeService.ChangePasswordAsync(employeeId, oldPassword, newPassword);

                TempData["Success"] = "Đã đổi mật khẩu thành công.";
                return RedirectToAction("ChangePassword");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View();
            }
        }

        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}