using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SLib23T1020224.BusinessLayer;
using SLib23T1020224.Models.DTOs;
using System.Threading.Tasks;

namespace SLib23T1020224.WebApp.Controllers
{
    [Authorize(Roles = $"{WebUserRoles.Administrator}")] // Trong tên quyền k được sử dụng dấu chấm phẩy
    public class MemberController(MemberService _memberService, MemberTypeService _memberTypeService) : Controller
    {
        private const int PageSize = 10;

        // Hiển thị danh sách: tìm theo tên (tương đối), lọc theo loại độc giả, trạng thái, có phân trang
        public async Task<IActionResult> Index(int page = 1, string? searchValue = "", int memberTypeId = 0, string? memberStatus = "")
        {
            var input = new MemberSearchInput()
            {
                Page = page,
                PageSize = PageSize,
                SearchValue = searchValue ?? string.Empty,
                MemberTypeId = memberTypeId,
                MemberStatus = memberStatus ?? string.Empty
            };
            var model = await _memberService.ListAsync(input);

            // Giữ lại điều kiện tìm kiếm/lọc (đã được chuẩn hóa) để hiển thị lại trên giao diện
            ViewBag.SearchValue = input.SearchValue;
            ViewBag.MemberTypeId = input.MemberTypeId;
            ViewBag.MemberStatus = input.MemberStatus;
            await LoadMemberTypesAsync(0, includeInactive: true);
            return View(model);
        }

        // Giao diện để bổ sung độc giả mới
        public async Task<IActionResult> Create()
        {
            ViewBag.Title = "Bổ sung độc giả mới";
            await LoadMemberTypesAsync(0, includeInactive: false);
            var model = new MemberDTO()
            {
                MemberId = 0
            };
            return View("Edit", model);
        }

        // Giao diện để nhập thông tin độc giả cần sửa
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.Title = "Cập nhật thông tin độc giả";
            if (id <= 0)
                return RedirectToAction("Index");

            var model = await _memberService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            await LoadMemberTypesAsync(model.MemberTypeId, includeInactive: false);
            return View(model);
        }

        public async Task<IActionResult> SaveData(MemberDTO data)
        {
            try
            {
                ViewBag.Title = data.MemberId == 0 ? "Bổ sung độc giả mới" : "Cập nhật thông tin độc giả";
                ModelState.Clear(); // Bỏ lỗi mặc định (tiếng Anh) do binding tự sinh, chỉ dùng lỗi tự viết bên dưới

                // Kiểm tra dữ liệu đầu vào
                if (string.IsNullOrWhiteSpace(data.MemberCode))
                {
                    ModelState.AddModelError(nameof(data.MemberCode), "Mã thẻ độc giả không được để trống!");
                }
                if (string.IsNullOrWhiteSpace(data.FullName))
                {
                    ModelState.AddModelError(nameof(data.FullName), "Họ và tên không được để trống!");
                }
                if (data.MemberTypeId <= 0)
                {
                    ModelState.AddModelError(nameof(data.MemberTypeId), "Vui lòng chọn loại độc giả!");
                }
                if (data.DateOfBirth.HasValue && data.DateOfBirth.Value.Date > DateTime.Today)
                {
                    ModelState.AddModelError(nameof(data.DateOfBirth), "Ngày sinh phải trước hôm nay!");
                }

                // Dựa vào giá trị của thuộc tính ModelState.IsValid để xác định dữ liệu đầu vào có hợp lệ hay không
                if (!ModelState.IsValid)
                {
                    await PrepareEditAsync(data);
                    return View("Edit", data);
                }

                if (data.MemberId == 0)
                {
                    await _memberService.AddAsync(data);
                    TempData["Success"] = "Đã bổ sung độc giả mới.";
                }
                else
                {
                    // Chỉ cập nhật thông tin cá nhân; trạng thái thẻ và ngày hết hạn không bị thay đổi
                    await _memberService.UpdateAsync(data);
                    TempData["Success"] = "Đã cập nhật thông tin độc giả.";
                }
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                // Lỗi nghiệp vụ từ tầng Service (trùng mã thẻ, email không hợp lệ...)
                ModelState.AddModelError(string.Empty, ex.Message);
                try { await PrepareEditAsync(data); } catch { /* bỏ qua, danh sách loại độc giả sẽ trống */ }
                return View("Edit", data);
            }
        }

        // Giao diện xác nhận xóa 1 độc giả
        public async Task<IActionResult> Delete(int id)
        {
            if (id <= 0)
                return RedirectToAction("Index");

            if (Request.Method == "POST")
            {
                try
                {
                    await _memberService.DeleteAsync(id);
                    TempData["Success"] = "Đã xóa độc giả.";
                    return RedirectToAction("Index");
                }
                catch (Exception ex)
                {
                    // Không xóa được (đã có phiếu mượn...): hiển thị lỗi ngay trên trang xác nhận
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var model = await _memberService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            return View(model);
        }

        // Khóa thẻ độc giả (Active -> Suspended)
        [HttpPost]
        public async Task<IActionResult> Lock(int id, string? returnUrl)
        {
            try
            {
                await _memberService.LockAsync(id);
                TempData["Success"] = "Đã khóa thẻ độc giả.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectBack(returnUrl);
        }

        // Mở khóa thẻ độc giả (Suspended -> Active)
        [HttpPost]
        public async Task<IActionResult> Unlock(int id, string? returnUrl)
        {
            try
            {
                await _memberService.UnlockAsync(id);
                TempData["Success"] = "Đã mở khóa thẻ độc giả.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = ex.Message;
            }
            return RedirectBack(returnUrl);
        }

        // Giao diện nhập ngày hết hạn mới để gia hạn thẻ (GET: hiển thị form, POST: thực hiện gia hạn)
        public async Task<IActionResult> Renew(int id, DateTime? newExpiredAt)
        {
            ViewBag.Title = "Gia hạn thẻ độc giả";
            if (id <= 0)
                return RedirectToAction("Index");

            var model = await _memberService.GetAsync(id);
            if (model == null)
                return RedirectToAction("Index");

            if (Request.Method == "POST")
            {
                if (!newExpiredAt.HasValue)
                {
                    ModelState.AddModelError("newExpiredAt", "Vui lòng nhập ngày hết hạn mới!");
                }
                else
                {
                    try
                    {
                        await _memberService.RenewAsync(id, newExpiredAt.Value);
                        TempData["Success"] = "Đã gia hạn thẻ độc giả.";
                        return RedirectToAction("Index");
                    }
                    catch (Exception ex)
                    {
                        ModelState.AddModelError(string.Empty, ex.Message);
                    }
                }
            }

            // Ngày hết hạn mới gợi ý: 1 năm kể từ ngày hết hạn hiện tại (hoặc từ hôm nay nếu thẻ đã hết hạn)
            DateTime baseDate = DateTime.Today;
            if (model.ExpiredAt.HasValue && model.ExpiredAt.Value.Date > baseDate)
                baseDate = model.ExpiredAt.Value.Date;
            ViewBag.NewExpiredAt = newExpiredAt ?? baseDate.AddYears(1);
            return View(model);
        }

        // Quay về trang trước đó (giữ nguyên bộ lọc, số trang) nếu là địa chỉ nội bộ, ngược lại về danh sách
        private IActionResult RedirectBack(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);
            return RedirectToAction("Index");
        }

        // Chuẩn bị dữ liệu để hiển thị lại form Edit (khi dữ liệu không hợp lệ)
        private async Task PrepareEditAsync(MemberDTO data)
        {
            await LoadMemberTypesAsync(data.MemberTypeId, includeInactive: false);

            // Form không gửi lên các thông tin chỉ-đọc (ngày đăng ký, ngày hết hạn, trạng thái) nên nạp lại từ CSDL để hiển thị
            if (data.MemberId > 0)
            {
                var existing = await _memberService.GetAsync(data.MemberId);
                if (existing != null)
                {
                    data.RegisteredAt = existing.RegisteredAt;
                    data.ExpiredAt = existing.ExpiredAt;
                    data.MemberStatus = existing.MemberStatus;
                }
            }
        }

        // Nạp danh sách loại độc giả cho ô chọn (includeInactive = true cho ô lọc)
        private async Task LoadMemberTypesAsync(int currentTypeId, bool includeInactive)
        {
            var types = await _memberTypeService.ListAsync();
            ViewBag.MemberTypes = types
                .Where(t => includeInactive || t.IsActive || t.MemberTypeId == currentTypeId)
                .OrderBy(t => t.TypeName)
                .Select(t => new SelectListItem(t.TypeName, t.MemberTypeId.ToString()))
                .ToList();
        }
    }
}