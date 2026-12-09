// Khai báo các thao tác truy vấn và ghi dữ liệu phòng dịch vụ mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Operation.Application.Abstractions
{
    internal interface IRoomRepository
    {
        // Đọc một trang phòng theo mã tăng dần.
        Task<List<RoomResponse>> GetPageAsync(PageWindow window, CancellationToken ct);
        // Đọc một phòng theo mã; không có trả null.
        Task<RoomResponse?> GetByIdAsync(long id, CancellationToken ct);
        // Tạo, lưu và trả phòng dịch vụ vừa tạo; tên trùng trả Duplicate.
        Task<Result<RoomResponse>> CreateAsync(string roomName, string roomType, CancellationToken ct);
        // Cập nhật dữ liệu được gửi cho phòng dịch vụ và trả phòng sau cập nhật.
        Task<Result<RoomResponse>> UpdateAsync(long id, UpdateRoomRequest request, CancellationToken ct);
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
