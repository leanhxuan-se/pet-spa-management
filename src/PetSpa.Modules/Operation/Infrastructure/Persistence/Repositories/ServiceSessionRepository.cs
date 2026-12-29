// Triển khai các thao tác truy vấn và ghi dữ liệu phiên dịch vụ qua EF Core.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Operation.Application;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Responses;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Repositories
{
    // Repository quản lý truy vấn và cập nhật bảng operation.service_session.
    internal class ServiceSessionRepository(OperationDbContext db) : IServiceSessionRepository
    {
        // Bắt đầu giao dịch cho thao tác thay đổi phiên dịch vụ.
        public Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct) => db.Database.BeginTransactionAsync(ct);

        // Đọc các phiên của danh sách chi tiết lịch hẹn.
        public Task<List<ServiceSession>> GetByBookingDetailIdsAsync(long[] bookingDetailIds, CancellationToken ct)
            => db.ServiceSessions.AsNoTracking()
                .Where(session => bookingDetailIds.Contains(session.BookingDetailId))
                .Include(session => session.Room)
                .Include(session => session.StaffAssignments)
                .OrderBy(session => session.BookingDetailId)
                .ToListAsync(ct);

        // Đọc mã dòng và trạng thái của các phiên còn trong hàng chờ; dùng chỉ mục ix_service_session_open_queue (D-25).
        public async Task<IReadOnlyList<OpenQueueSession>> GetOpenQueueSessionsAsync(CancellationToken ct)
            => await db.ServiceSessions.AsNoTracking()
                .Where(session => session.QueueClosedAt == null)
                .Select(session => new OpenQueueSession(session.BookingDetailId, session.Status))
                .ToListAsync(ct);

        // Đánh dấu các phiên đã rời hẳn hàng chờ bằng một câu UPDATE; phiên đã đóng giữ mốc cũ.
        // Không đổi updated_at vì đây là sổ sách của hàng chờ, không phải thay đổi của phiên.
        public Task CloseQueueAsync(IReadOnlyCollection<long> bookingDetailIds, DateTime closedAt, CancellationToken ct)
        {
            var ids = bookingDetailIds.ToArray();
            return db.ServiceSessions
                .Where(session => ids.Contains(session.BookingDetailId) && session.QueueClosedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.QueueClosedAt, closedAt), ct);
        }

        // Kiểm tra có phiên nào đã được tạo cho các chi tiết lịch hẹn được chỉ định.
        public Task<bool> HasSessionsForDetailsAsync(long[] bookingDetailIds, CancellationToken ct)
            => db.ServiceSessions.AnyAsync(session => bookingDetailIds.Contains(session.BookingDetailId), ct);

        // Kiểm tra phòng đang có phiên thực hiện, có thể loại trừ một phiên.
        public Task<bool> HasRunningRoomSessionAsync(long roomId, CancellationToken ct)
            => db.ServiceSessions.AnyAsync(session => session.RoomId == roomId
                && session.Status == ServiceSessionStatus.IN_PROGRESS, ct);

        // Đưa nhóm phiên dịch vụ mới vào danh sách chờ lưu.
        public void AddRange(IReadOnlyCollection<ServiceSession> sessions) => db.ServiceSessions.AddRange(sessions);

        // Khóa phiên rồi đọc kèm phòng và toàn bộ phân công (kèm thông tin nhân viên) để cập nhật hoặc bắt đầu phiên.
        public async Task<ServiceSession?> GetForUpdateAsync(long id, CancellationToken ct)
        {
            await db.LockSessionAsync(id, ct);
            return await db.ServiceSessions
                .Include(s => s.Room)
                .Include(s => s.StaffAssignments)
                    .ThenInclude(sa => sa.Staff)
                .FirstOrDefaultAsync(s => s.Id == id, ct);
        }

        // Đọc chi tiết phiên dịch vụ không tracking để kiểm tra quyền truy cập và trả dữ liệu cho client.
        public async Task<ServiceSession?> GetByIdReadOnlyAsync(long id, CancellationToken ct)
        {
            return await db.ServiceSessions
                .AsNoTracking()
                .Include(s => s.Room)
                .Include(s => s.StaffAssignments)
                .FirstOrDefaultAsync(s => s.Id == id, ct);
        }

        // Truy vấn phiên gắn với phân công còn hiệu lực của nhân viên: phiên chưa xong, phiên hoàn tất
        // và phiên dừng vì sự cố trong khoảng (OPS-11). Sự cố giữ phân công nên nhân viên vẫn thấy việc đã nhận (D-24).
        public async Task<IReadOnlyList<MyServiceSessionResponse>> GetActiveAssignedSessionsByStaffIdAsync(long staffId, PersonalDateWindow window, CancellationToken ct)
        {
            var (startUtc, endUtc) = (window.StartUtc, window.EndUtc);
            return await db.StaffAssignments
                .AsNoTracking()
                .Where(sa => sa.StaffId == staffId && sa.RevokedAt == null
                    && (sa.ServiceSession.Status == ServiceSessionStatus.WAITING
                        || sa.ServiceSession.Status == ServiceSessionStatus.IN_PROGRESS
                        || (sa.ServiceSession.FinishedAt >= startUtc && sa.ServiceSession.FinishedAt < endUtc)
                        || (sa.ServiceSession.Status == ServiceSessionStatus.INTERRUPTED
                            && sa.ServiceSession.InterruptedAt >= startUtc && sa.ServiceSession.InterruptedAt < endUtc)))
                .OrderBy(sa => sa.ServiceSession.ExpectedStartAt == null)
                .ThenBy(sa => sa.ServiceSession.ExpectedStartAt)
                .ThenBy(sa => sa.ServiceSessionId)
                .Select(sa => new MyServiceSessionResponse(
                    sa.Id,
                    sa.AssignedAt,
                    sa.ServiceSessionId,
                    sa.ServiceSession.BookingDetailId,
                    sa.ServiceSession.RoomId,
                    sa.ServiceSession.Room.RoomName,
                    sa.ServiceSession.Status,
                    sa.ServiceSession.ExpectedStartAt,
                    sa.ServiceSession.ExpectedFinishAt,
                    sa.ServiceSession.StartedAt,
                    sa.ServiceSession.FinishedAt,
                    null))
                .ToListAsync(ct);
        }

        // Khóa các nhân viên theo mã tăng dần.
        public Task LockStaffAsync(IReadOnlyCollection<long> staffIds, CancellationToken ct)
            => db.LockStaffAsync(staffIds.ToArray(), ct);

        // Khóa phòng rồi đọc thông tin phòng (không tracking).
        public async Task<Room?> GetRoomForUpdateAsync(long roomId, CancellationToken ct)
        {
            await db.LockRoomAsync(roomId, ct);
            return await db.Rooms
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == roomId, ct);
        }

        // Kiểm tra phòng có phiên hiệu lực nào khác giao khoảng [startUtc, endUtc) hay không.
        public async Task<bool> HasOverlappingRoomSessionAsync(
            long roomId,
            DateTime startUtc,
            DateTime endUtc,
            long excludeSessionId,
            CancellationToken ct)
        {
            return await db.ServiceSessions
                .AsNoTracking()
                .AnyAsync(s =>
                    s.RoomId == roomId
                    && s.Id != excludeSessionId
                    && (s.Status == ServiceSessionStatus.WAITING || s.Status == ServiceSessionStatus.IN_PROGRESS)
                    && s.ExpectedStartAt != null
                    && s.ExpectedFinishAt != null
                    && s.ExpectedStartAt < endUtc
                    && s.ExpectedFinishAt > startUtc,
                    ct);
        }

        // Trả về các staffId có ca làm SCHEDULED hoặc WORKING bao phủ trọn [startTime, endTime] trong ngày shiftDate.
        public async Task<IReadOnlyList<long>> GetStaffIdsWithCoveringShiftAsync(
            IReadOnlyCollection<long> staffIds,
            DateOnly shiftDate,
            TimeOnly startTime,
            TimeOnly endTime,
            CancellationToken ct)
        {
            if (staffIds.Count == 0)
                return [];

            return await db.StaffShifts
                .AsNoTracking()
                .Where(sh =>
                    staffIds.Contains(sh.StaffId)
                    && (sh.Status == StaffShiftStatus.SCHEDULED || sh.Status == StaffShiftStatus.WORKING)
                    && sh.ShiftDate == shiftDate
                    && sh.StartTime <= startTime
                    && sh.EndTime >= endTime)
                .Select(sh => sh.StaffId)
                .Distinct()
                .ToListAsync(ct);
        }

        // Trả về các staffId đang có phân công còn hiệu lực trùng khoảng [startUtc, endUtc) trên phiên hiệu lực khác.
        public async Task<IReadOnlyList<long>> GetStaffIdsWithOverlappingAssignmentAsync(
            IReadOnlyCollection<long> staffIds,
            DateTime startUtc,
            DateTime endUtc,
            long excludeSessionId,
            CancellationToken ct)
        {
            if (staffIds.Count == 0)
                return [];

            return await db.StaffAssignments
                .AsNoTracking()
                .Where(sa =>
                    staffIds.Contains(sa.StaffId)
                    && sa.RevokedAt == null
                    && sa.ServiceSessionId != excludeSessionId
                    && (sa.ServiceSession.Status == ServiceSessionStatus.WAITING || sa.ServiceSession.Status == ServiceSessionStatus.IN_PROGRESS)
                    && sa.ServiceSession.ExpectedStartAt != null
                    && sa.ServiceSession.ExpectedFinishAt != null
                    && sa.ServiceSession.ExpectedStartAt < endUtc
                    && sa.ServiceSession.ExpectedFinishAt > startUtc)
                .Select(sa => sa.StaffId)
                .Distinct()
                .ToListAsync(ct);
        }

        // Lưu thay đổi phiên dịch vụ xuống cơ sở dữ liệu.
        public async Task SaveChangesAsync(CancellationToken ct)
        {
            await db.SaveChangesAsync(ct);
        }
    }
}
