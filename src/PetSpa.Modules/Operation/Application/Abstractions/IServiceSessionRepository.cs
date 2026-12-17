// Khai báo các thao tác truy vấn và ghi dữ liệu phiên dịch vụ mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Responses;
using Microsoft.EntityFrameworkCore.Storage;

namespace PetSpa.Modules.Operation.Application.Abstractions
{
    // Giao diện làm việc với bảng operation.service_session và các ràng buộc liên quan.
    internal interface IServiceSessionRepository
    {
        // Bắt đầu giao dịch cho thao tác thay đổi phiên dịch vụ.
        Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct);
        // Đọc các phiên của danh sách chi tiết lịch hẹn.
        Task<List<ServiceSession>> GetByBookingDetailIdsAsync(long[] bookingDetailIds, CancellationToken ct);
        // Đọc mã dòng và trạng thái của các phiên còn trong hàng chờ của quầy (D-25).
        Task<IReadOnlyList<OpenQueueSession>> GetOpenQueueSessionsAsync(CancellationToken ct);
        // Đánh dấu các phiên đã rời hẳn hàng chờ; phiên đã đóng giữ mốc cũ nên gọi lại không đổi gì.
        Task CloseQueueAsync(IReadOnlyCollection<long> bookingDetailIds, DateTime closedAt, CancellationToken ct);
        // Kiểm tra có phiên nào đã được tạo cho các chi tiết lịch hẹn được chỉ định.
        Task<bool> HasSessionsForDetailsAsync(long[] bookingDetailIds, CancellationToken ct);
        // Kiểm tra phòng đang có phiên thực hiện, có thể loại trừ một phiên.
        Task<bool> HasRunningRoomSessionAsync(long roomId, CancellationToken ct);
        // Đưa nhóm phiên dịch vụ mới vào danh sách chờ lưu.
        void AddRange(IReadOnlyCollection<ServiceSession> sessions);

        // Lấy phiên dịch vụ theo Id kèm phòng và danh sách phân công (có tracking để cập nhật).
        Task<ServiceSession?> GetByIdWithDetailsAsync(long id, CancellationToken ct);

        // Đọc chi tiết phiên dịch vụ theo Id kèm phòng và phân công (không tracking phục vụ xem chi tiết).
        Task<ServiceSession?> GetByIdReadOnlyAsync(long id, CancellationToken ct);

        // Lấy phiên có phân công còn hiệu lực của nhân viên: mọi phiên chưa xong, phiên hoàn tất hoặc dừng vì sự cố trong khoảng ngày.
        Task<IReadOnlyList<MyServiceSessionResponse>> GetActiveAssignedSessionsByStaffIdAsync(long staffId, PersonalDateWindow window, CancellationToken ct);

        // Lấy thông tin phòng theo Id để kiểm tra khả dụng khi điều chỉnh phiên.
        Task<Room?> GetRoomByIdAsync(long roomId, CancellationToken ct);

        // Kiểm tra phòng đích có trùng lịch với phiên hiệu lực khác ngoài excludeSessionId hay không.
        Task<bool> HasOverlappingRoomSessionAsync(long roomId, DateTime startUtc, DateTime endUtc, long excludeSessionId, CancellationToken ct);

        // Lọc ra các nhân viên trong danh sách có ca làm (SCHEDULED/WORKING) bao phủ trọn khoảng giờ mới.
        Task<IReadOnlyList<long>> GetStaffIdsWithCoveringShiftAsync(IReadOnlyCollection<long> staffIds, DateOnly shiftDate, TimeOnly startTime, TimeOnly endTime, CancellationToken ct);

        // Lọc ra các nhân viên trong danh sách đang có phân công hiệu lực khác trùng khung giờ mới.
        Task<IReadOnlyList<long>> GetStaffIdsWithOverlappingAssignmentAsync(IReadOnlyCollection<long> staffIds, DateTime startUtc, DateTime endUtc, long excludeSessionId, CancellationToken ct);

        // Lưu thay đổi phiên dịch vụ xuống cơ sở dữ liệu.
        Task SaveChangesAsync(CancellationToken ct);
    }

    // Phiên còn trong hàng chờ: mã dòng dịch vụ và trạng thái, đủ để phân loại nhóm mà không nạp cả phiên.
    internal sealed record OpenQueueSession(long BookingDetailId, ServiceSessionStatus Status);
}
