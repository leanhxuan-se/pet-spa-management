// Khai báo các thao tác truy vấn và ghi dữ liệu phân công nhân viên mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Operation.Domain.Entities;

namespace PetSpa.Modules.Operation.Application.Abstractions
{
    // Giao diện làm việc với bảng operation.staff_assignment và các điều kiện ràng buộc liên quan.
    internal interface IStaffAssignmentRepository
    {
        // Khóa hàng phiên đến hết giao dịch rồi đọc phiên kèm phòng và toàn bộ phân công để đổi/hủy phân công (D-28).
        Task<ServiceSession?> GetSessionForUpdateAsync(long serviceSessionId, CancellationToken ct);

        // Khóa hàng nhân viên đến hết giao dịch rồi đọc hồ sơ, để kiểm tra trạng thái, ca làm và phân công (D-28).
        Task<Staff?> GetStaffForUpdateAsync(long staffId, CancellationToken ct);

        // Kiểm tra nhân viên có ca làm SCHEDULED hoặc WORKING bao phủ trọn khoảng giờ dự kiến của phiên.
        Task<bool> HasCoveringShiftAsync(long staffId, DateOnly shiftDate, TimeOnly startTime, TimeOnly endTime, CancellationToken ct);

        // Kiểm tra nhân viên có phân công hiệu lực khác trùng khung giờ trên phiên chưa hoàn tất/chưa hủy hay không.
        Task<bool> HasOverlappingActiveAssignmentAsync(long staffId, DateTime startUtc, DateTime endUtc, long excludeSessionId, CancellationToken ct);

        // Thêm bản ghi phân công mới vào DbContext.
        Task AddAsync(StaffAssignment assignment, CancellationToken ct);

        // Lưu thay đổi xuống cơ sở dữ liệu.
        Task SaveChangesAsync(CancellationToken ct);

        // Thực thi chuỗi thao tác ghi phân công và thông báo trong cùng một database transaction.
        Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct);
    }
}
