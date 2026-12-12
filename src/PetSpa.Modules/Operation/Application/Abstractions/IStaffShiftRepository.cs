// Khai báo các thao tác truy vấn và ghi dữ liệu ca làm của nhân viên mà tầng nghiệp vụ sử dụng.
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Responses;

namespace PetSpa.Modules.Operation.Application.Abstractions
{
    internal sealed record StaffShiftCursor(DateOnly ShiftDate, TimeOnly StartTime, long Id);

    internal sealed record StaffShiftStaffInfo(long Id, string FullName, StaffStatus Status, StaffRole Role);

    internal interface IStaffShiftRepository
    {
        Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct);

        // Đọc ca của nhân viên có ngày làm trong khoảng, kèm mọi ca đang WORKING.
        Task<IReadOnlyList<StaffShiftResponse>> GetByStaffIdAsync(long staffId, PersonalDateWindow window, CancellationToken ct);

        // Đọc một trang ca làm theo bộ lọc và cursor.
        Task<IReadOnlyList<StaffShiftResponse>> GetPageAsync(
            DateOnly? date,
            long? staffId,
            StaffShiftStatus? status,
            StaffShiftCursor? after,
            int limit,
            CancellationToken ct);

        // Đọc mã, tên và trạng thái nhân viên phục vụ kiểm tra ca làm.
        Task<StaffShiftStaffInfo?> GetStaffInfoAsync(long staffId, CancellationToken ct);

        // Kiểm tra ca còn hiệu lực của nhân viên có giao với khung giờ yêu cầu.
        Task<bool> HasOverlappingShiftAsync(
            long staffId,
            DateOnly shiftDate,
            TimeOnly startTime,
            TimeOnly endTime,
            long? excludeShiftId,
            CancellationToken ct);

        // Đọc ca làm của nhân viên theo mã và trả kết quả tìm thấy.
        Task<StaffShift?> GetByIdAsync(long id, CancellationToken ct);

        // Đọc ca làm theo mã kèm thông tin nhân viên.
        Task<StaffShift?> GetByIdWithStaffAsync(long id, CancellationToken ct);

        // Tìm các phiên đã phân công từng được ca cũ bao phủ nhưng sẽ nằm ngoài ca mới.
        Task<IReadOnlyList<long>> GetConflictingSessionIdsForShiftUpdateAsync(
            long staffId,
            DateTime oldShiftStartUtc,
            DateTime oldShiftEndUtc,
            DateTime newShiftStartUtc,
            DateTime newShiftEndUtc,
            CancellationToken ct);

        // Kiểm tra nhân viên có phân công còn hiệu lực trong khung giờ của ca.
        Task<bool> HasActiveAssignedSessionsInWindowAsync(
            long staffId,
            DateTime shiftStartUtc,
            DateTime shiftEndUtc,
            CancellationToken ct);

        // Kiểm tra nhân viên còn phân công trên phiên đang thực hiện.
        Task<bool> HasInProgressAssignedSessionsAsync(long staffId, CancellationToken ct);

        // Đưa bản ghi mới vào danh sách chờ lưu.
        Task AddAsync(StaffShift shift, CancellationToken ct);

        // Ghi các thay đổi đang được theo dõi xuống cơ sở dữ liệu.
        Task SaveChangesAsync(CancellationToken ct);
    }
}
