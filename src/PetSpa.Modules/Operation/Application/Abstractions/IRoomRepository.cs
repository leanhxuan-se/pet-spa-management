// Khai báo các thao tác truy vấn và ghi dữ liệu phòng dịch vụ mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Operation.Application.Abstractions
{
    internal interface IRoomRepository
    {
        // Đọc danh sách phòng dịch vụ.
        Task<List<RoomResponse>> GetAsync(CancellationToken ct);

        // Đọc một trang phòng theo mã tăng dần.
        Task<List<RoomResponse>> GetPageAsync(PageWindow window, CancellationToken ct);
        // Tạo và lưu phòng dịch vụ.
        Task<List<RoomResponse>> CreateAsync(CreateRoomRequest request, CancellationToken ct);
        // Cập nhật dữ liệu được gửi cho phòng dịch vụ.
        Task<Result<List<RoomResponse>>> UpdateAsync(long id, UpdateRoomRequest request, CancellationToken ct);
        // Đọc danh sách phòng trống tại thời điểm được chỉ định.
        Task<List<RoomResponse>> GetAvailableAtAsync(DateTime nowUtc, CancellationToken ct);
        // Đọc danh sách phòng không khả dụng tại thời điểm được chỉ định.
        Task<List<RoomResponse>> GetUnAvailableAtAsync(DateTime nowUtc, CancellationToken ct);
        // Đọc danh sách phòng trống trong khoảng giờ được chỉ định.
        Task<List<RoomResponse>> GetAvailableAsync(DateTime startTime, DateTime endTime, CancellationToken ct);
        // Đọc danh sách phòng không khả dụng trong khoảng giờ được chỉ định.
        Task<List<RoomResponse>> GetUnAvailableAsync(DateTime startTime, DateTime endTime, CancellationToken ct);
    }
}
