// Khai báo các thao tác đọc và ghi hồ sơ khách hàng mà tầng nghiệp vụ sử dụng.
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.SharedKernel.Http;
using CustomerTable = PetSpa.Modules.Customer.Domain.Entities.Customer;

namespace PetSpa.Modules.Customer.Application.Abstractions;

// Kết quả lưu hồ sơ: thành công, hoặc trùng số điện thoại hay email với hồ sơ khác.
internal enum CustomerSaveResult { Saved, DuplicatePhone, DuplicateEmail }

internal interface ICustomerRepository
{
    // Mở giao dịch ghi cho hồ sơ khách hàng.
    Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct);
    // Đọc một trang khách ACTIVE; `name` khớp một phần họ tên, `phoneDigits` khớp một phần số điện thoại (null = không lọc).
    Task<List<CustomerResponse>> GetPageAsync(string? name, string? phoneDigits, PageWindow window, CancellationToken ct);
    // Đọc khách hàng theo mã.
    Task<CustomerResponse?> GetByIdAsync(long id, CancellationToken ct);
    // Tải khách hàng kèm thú cưng (có theo dõi thay đổi) để cập nhật.
    Task<CustomerTable?> GetTrackedAsync(long id, CancellationToken ct);
    // Đánh dấu hồ sơ mới để thêm khi lưu.
    void Add(CustomerTable customer);
    // Lưu hồ sơ và báo lỗi trùng thông tin liên hệ.
    Task<CustomerSaveResult> SaveAsync(CustomerTable customer, CancellationToken ct);
}
