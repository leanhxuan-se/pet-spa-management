// Khai báo các thao tác đọc và xử lý hồ sơ khách hàng cho tầng gọi.
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Customer.Application.Abstractions
{
    public interface ICustomerService
    {
        // Đọc danh sách khách hàng ACTIVE, có thể tìm theo tên hoặc số điện thoại.
        Task<Result<CursorPage<CustomerResponse>>> GetAsync(
            string? keyword, PageWindow window, CancellationToken ct);

        // Đọc khách hàng theo mã và trả kết quả tìm thấy.
        Task<Result<CustomerResponse>> GetByIdAsync(
            long id,
            CancellationToken ct);

        // Tạo và lưu khách hàng.
        Task<Result<CustomerResponse>> CreateAsync(
            CreateCustomerRequest req,
            CancellationToken ct);

        // Cập nhật dữ liệu được gửi cho khách hàng.
        Task<Result<CustomerResponse>> UpdateAsync(
            long id,
            UpdateCustomerRequest req,
            CancellationToken ct);
    }
}
