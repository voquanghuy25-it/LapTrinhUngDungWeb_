using SLib23T1020224.DataLayer.Interfaces;
using SLib23T1020224.Models.Constants;
using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.BusinessLayer;

public class BookCopyService
{
    private static readonly string[] ValidConditions = { "New", "Good", "Fair", "Damaged" };
    private static readonly string[] ValidStatuses = { "Available", "OnLoan", "Reserved", "Lost", "Withdrawn" };

    private readonly IBookCopyRepository _repository;

    public BookCopyService(IBookCopyRepository repository)
    {
        _repository = repository;
    }

    public Task<List<BookCopyDTO>> ListByBookIdAsync(int bookId) => _repository.ListByBookIdAsync(bookId);
    public Task<BookCopyDTO?> GetAsync(int bookCopyId) => _repository.GetAsync(bookCopyId);
    public Task<List<Location>> GetLocationsAsync() => _repository.GetLocationsAsync();

    // [NGHIỆP VỤ: TÍNH SỐ THỨ TỰ MÃ VẠCH TIẾP THEO ĐỂ HIỂN THỊ XEM TRƯỚC]
    public async Task<int> GetNextBarcodeNumberAsync()
    {
        return await _repository.GetMaxAutoBarcodeNumberAsync() + 1;
    }

    // [NGHIỆP VỤ: THÊM 1 HOẶC HÀNG LOẠT BẢN SAO SÁCH]
    // Hỗ trợ 2 chế độ:
    // - Nhập mã vạch thủ công: Chỉ cho phép Số lượng = 1
    // - Để trống mã vạch: Tự động sinh nối tiếp dãy BC000001 -> BCxxxxxx cho toàn bộ số lượng nhập
    public async Task<(bool Success, string Message)> AddCopiesAsync(BookCopy template, int quantity = 1)
    {
        if (template.BookId <= 0)
            return (false, "Đầu sách không hợp lệ.");

        if (quantity < 1 || quantity > 100)
            return (false, "Số lượng bản sao mỗi lần thêm phải từ 1 đến 100.");

        if (template.AcquisitionPrice.HasValue && template.AcquisitionPrice.Value < 0)
            return (false, "Giá nhập phải lớn hơn hoặc bằng 0.");

        if (string.IsNullOrWhiteSpace(template.CopyCondition))
            template.CopyCondition = "Good";
        if (!ValidConditions.Contains(template.CopyCondition))
            return (false, "Tình trạng vật lý của sách không hợp lệ.");

        string? cleanNotes = string.IsNullOrWhiteSpace(template.Notes) ? null : template.Notes.Trim();
        if (cleanNotes != null && cleanNotes.Length > 500)
            cleanNotes = cleanNotes[..500];

        // CHẾ ĐỘ 1: Thủ thư tự nhập mã vạch cụ thể
        if (!string.IsNullOrWhiteSpace(template.Barcode))
        {
            if (quantity > 1)
                return (false, "Khi tự nhập mã vạch cụ thể, số lượng phải là 1. Hãy để trống mã vạch nếu muốn hệ thống tự sinh hàng loạt.");

            string barcode = template.Barcode.Trim();
            if (barcode.Length > 50)
                return (false, "Mã vạch không được vượt quá 50 ký tự.");

            if (await _repository.IsBarcodeExistsAsync(barcode))
                return (false, $"Mã vạch '{barcode}' đã tồn tại trong hệ thống.");

            template.Barcode = barcode;
            template.CopyStatus = DatabaseConstants.BOOKCOPIES_COPYSTATUS_AVAILABLE;
            template.Notes = cleanNotes;

            await _repository.AddAsync(template);
            return (true, $"Đã bổ sung bản sao '{barcode}' thành công.");
        }

        // CHẾ ĐỘ 2: Để trống mã vạch -> Hệ thống tự sinh dãy BC000001... nối tiếp
        int nextNum = await _repository.GetMaxAutoBarcodeNumberAsync() + 1;
        var copiesToAdd = new List<BookCopy>(quantity);

        for (int i = 0; i < quantity; i++)
        {
            string autoBarcode = $"BC{nextNum + i:D6}";
            while (await _repository.IsBarcodeExistsAsync(autoBarcode))
            {
                nextNum++;
                autoBarcode = $"BC{nextNum + i:D6}";
            }

            copiesToAdd.Add(new BookCopy
            {
                BookId = template.BookId,
                Barcode = autoBarcode,
                LocationId = template.LocationId,
                AcquisitionDate = template.AcquisitionDate,
                AcquisitionPrice = template.AcquisitionPrice,
                CopyCondition = template.CopyCondition,
                CopyStatus = DatabaseConstants.BOOKCOPIES_COPYSTATUS_AVAILABLE,
                Notes = cleanNotes
            });
        }

        await _repository.AddBatchAsync(copiesToAdd);

        if (quantity == 1)
            return (true, $"Đã bổ sung 1 bản sao với mã tự sinh: {copiesToAdd[0].Barcode}.");

        return (true, $"Đã bổ sung {quantity} bản sao từ {copiesToAdd.First().Barcode} đến {copiesToAdd.Last().Barcode}.");
    }

    // [NGHIỆP VỤ: SỬA THÔNG TIN HÀNH CHÍNH CỦA BẢN SAO]
    // Chỉ cho sửa Barcode, Vị trí kệ, Tình trạng vật lý, Ngày/Giá nhập, Ghi chú.
    // Ép giữ nguyên CopyStatus hiện tại để tránh thủ thư sửa tay trạng thái lưu thông.
    public async Task<(bool Success, string Message)> UpdateInfoAsync(BookCopy data)
    {
        var existing = await _repository.GetAsync(data.BookCopyId);
        if (existing == null)
            return (false, "Không tìm thấy bản sao cần cập nhật.");

        if (string.IsNullOrWhiteSpace(data.Barcode))
            return (false, "Mã vạch (Barcode) không được để trống.");

        data.Barcode = data.Barcode.Trim();
        if (data.Barcode.Length > 50)
            return (false, "Mã vạch không được vượt quá 50 ký tự.");

        if (await _repository.IsBarcodeExistsAsync(data.Barcode, data.BookCopyId))
            return (false, $"Mã vạch '{data.Barcode}' đã thuộc về một bản sao khác.");

        if (data.AcquisitionPrice.HasValue && data.AcquisitionPrice.Value < 0)
            return (false, "Giá nhập phải lớn hơn hoặc bằng 0.");

        if (!ValidConditions.Contains(data.CopyCondition))
            return (false, "Tình trạng vật lý của sách không hợp lệ.");

        // Giữ nguyên trạng thái lưu thông (muốn đổi trạng thái phải dùng ChangeStatusAsync)
        data.CopyStatus = existing.CopyStatus;
        data.Notes = string.IsNullOrWhiteSpace(data.Notes) ? null : data.Notes.Trim();
        if (data.Notes != null && data.Notes.Length > 500)
            data.Notes = data.Notes[..500];

        bool ok = await _repository.UpdateAsync(data);
        return ok ? (true, $"Đã cập nhật thông tin bản sao '{data.Barcode}'.") : (false, "Cập nhật bản sao không thành công.");
    }

    // [NGHIỆP VỤ: ĐỔI TRẠNG THÁI BẢN SAO CÓ KIỂM SOÁT (BÁO MẤT / RÚT KHỎI KHO / KHÔI PHỤC)]
    // - Chặn tuyệt đối nếu bản sao đang được độc giả mượn (OnLoan)
    // - Bắt buộc nhập lý do và tự động nối nhật ký kèm ngày giờ vào cột Notes
    public async Task<(bool Success, string Message)> ChangeStatusAsync(int bookCopyId, string newStatus, string? reason)
    {
        var existing = await _repository.GetAsync(bookCopyId);
        if (existing == null)
            return (false, "Không tìm thấy bản sao.");

        if (!ValidStatuses.Contains(newStatus) || newStatus == DatabaseConstants.BOOKCOPIES_COPYSTATUS_ONLOAN)
            return (false, "Trạng thái chuyển đổi không hợp lệ.");

        if (existing.CopyStatus == DatabaseConstants.BOOKCOPIES_COPYSTATUS_ONLOAN)
            return (false, "Bản sao đang được độc giả mượn (OnLoan), không thể đổi trạng thái trực tiếp. Vui lòng xử lý qua chức năng Trả sách.");

        if (existing.CopyStatus == newStatus)
            return (false, "Bản sao đã ở trạng thái này rồi.");

        if (string.IsNullOrWhiteSpace(reason))
            return (false, "Vui lòng nhập lý do thực hiện thao tác này.");

        string actionLabel = newStatus switch
        {
            "Lost" => "Báo mất",
            "Withdrawn" => "Rút khỏi kho",
            "Available" => "Khôi phục về kho",
            _ => newStatus
        };

        // Ghi vết thời gian + thao tác + lý do vào Ghi chú
        string logEntry = $"[{DateTime.Now:dd/MM/yyyy HH:mm} - {actionLabel}]: {reason.Trim()}";
        string combinedNotes = string.IsNullOrWhiteSpace(existing.Notes)
            ? logEntry
            : $"{existing.Notes} | {logEntry}";

        if (combinedNotes.Length > 500)
            combinedNotes = combinedNotes[..500];

        existing.CopyStatus = newStatus;
        existing.Notes = combinedNotes;

        bool ok = await _repository.UpdateAsync(existing);
        return ok
            ? (true, $"Đã {actionLabel.ToLowerInvariant()} cho bản sao '{existing.Barcode}'.")
            : (false, "Không thể cập nhật trạng thái bản sao.");
    }

    // [NGHIỆP VỤ: XÓA VẬT LÝ BẢN SAO CÓ KIỂM SOÁT]
    // Chỉ cho phép xóa bản sao nhập nhầm chưa bao giờ được mượn.
    // Nếu đã có lịch sử mượn trả -> hướng dẫn dùng chức năng "Rút khỏi kho" (Withdrawn).
    public async Task<(bool Success, string Message)> DeleteAsync(int bookCopyId)
    {
        var copy = await _repository.GetAsync(bookCopyId);
        if (copy == null)
            return (false, "Bản sao không tồn tại.");

        if (copy.CopyStatus == DatabaseConstants.BOOKCOPIES_COPYSTATUS_ONLOAN)
            return (false, "Không thể xóa bản sao đang được độc giả mượn.");

        if (await _repository.HasLoanHistoryAsync(bookCopyId))
            return (false, $"Bản sao '{copy.Barcode}' đã từng được mượn nên không thể xóa. Hãy dùng chức năng 'Rút khỏi kho' để ngừng lưu hành.");

        bool ok = await _repository.DeleteAsync(bookCopyId);
        return ok ? (true, $"Đã xóa bản sao '{copy.Barcode}'.") : (false, "Xóa bản sao không thành công.");
    }
}