// Khai báo các thao tác đọc và xử lý hồ sơ thú cưng cho tầng gọi.
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.Modules.Customer.Endpoints.Requests;

namespace PetSpa.Modules.Customer.Application.Abstractions
{
    public interface IPetServices
    {
        // Đọc thú cưng theo mã và trả kết quả tìm thấy.
        Task<Result<PetResponse>> GetByIdAsync(
            long id, 
            CancellationToken ct);

        // Lấy danh sách theo mã liên quan.
        Task<Result<List<PetResponse>>> GetAllByIdAsync(
            long id, 
            CancellationToken ct);

        // Tạo và lưu thú cưng cho khách hàng ở đường dẫn.
        Task<Result<PetResponse>> CreateAsync(
            long customerId,
            CreatePetRequest req, 
            CancellationToken ct);

        // Cập nhật dữ liệu được gửi cho thú cưng.
        Task<Result<PetResponse>> UpdateAsync(
            long id, 
            UpdatePetRequest req, 
            CancellationToken ct);
    }
}
