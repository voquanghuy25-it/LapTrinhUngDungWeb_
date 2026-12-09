using SLib23T1020224.Models.DTOs;
using SLib23T1020224.Models.Entities;

namespace SLib23T1020224.DataLayer.Interfaces;

public interface IBookCopyRepository
{
    Task<List<BookCopyDTO>> ListByBookIdAsync(int bookId);
    Task<BookCopyDTO?> GetAsync(int bookCopyId);
    Task<bool> IsBarcodeExistsAsync(string barcode, int ignoreBookCopyId = 0);
    Task<bool> HasLoanHistoryAsync(int bookCopyId);
    Task<int> GetMaxAutoBarcodeNumberAsync();
    Task<int> AddAsync(BookCopy data);
    Task AddBatchAsync(IEnumerable<BookCopy> copies);
    Task<bool> UpdateAsync(BookCopy data);
    Task<bool> DeleteAsync(int bookCopyId);
    Task<List<Location>> GetLocationsAsync();
}