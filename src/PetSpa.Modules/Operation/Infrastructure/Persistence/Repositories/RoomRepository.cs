// Triển khai các thao tác truy vấn và ghi dữ liệu phòng dịch vụ qua EF Core.
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Repositories
{
    internal class RoomRepository(OperationDbContext db) : IRoomRepository
    {
        private const string RoomNameIndex = "IX_room_room_name";

        // Đọc một trang phòng; đọc thêm một phòng để biết còn trang sau.
        public Task<List<RoomResponse>> GetPageAsync(PageWindow window, CancellationToken ct)
            => db.Rooms
                .AsNoTracking()
                .OrderBy(x => x.Id)
                .Skip(window.Skip).Take(window.Take)
                .Select(x => new RoomResponse(x.Id, x.RoomName, x.RoomType, x.Status))
                .ToListAsync(ct);

        // Đọc một phòng theo mã.
        public Task<RoomResponse?> GetByIdAsync(long id, CancellationToken ct)
            => db.Rooms
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new RoomResponse(x.Id, x.RoomName, x.RoomType, x.Status))
                .FirstOrDefaultAsync(ct);

        // Tạo phòng ở trạng thái khả dụng và trả phòng vừa lưu; tên trùng trả Duplicate.
        public async Task<Result<RoomResponse>> CreateAsync(string roomName, string roomType, CancellationToken ct)
        {
            // Khởi tạo phòng mới ở trạng thái khả dụng.
            var room = new Room
            {
                RoomName = roomName,
                RoomType = roomType,
                Status = RoomStatus.AVAILABLE,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            // Lưu phòng rồi trả phòng vừa tạo.
            db.Rooms.Add(room);
            if (!await TrySaveChangesAsync(ct))
                return DuplicateName();
            return Result<RoomResponse>.Created(ToResponse(room));
        }

        // Cập nhật phòng trong một giao dịch và kiểm tra các phiên còn sử dụng phòng.
        public async Task<Result<RoomResponse>> UpdateAsync(long id, UpdateRoomRequest request, CancellationToken ct)
        {
            // Mở giao dịch, khóa phòng (D-28) rồi đọc phòng cần cập nhật.
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.LockRoomAsync(id, ct);
            var room = await db.Rooms.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (room is null)
                return Result<RoomResponse>.NotFound("Không tìm thấy phòng.");

            var now = DateTime.UtcNow;
            // Chặn đổi trạng thái nếu phòng còn phiên đang chạy hoặc còn được đặt.
            if (request.Status is { } status && status != room.Status &&
                await db.ServiceSessions.AnyAsync(session => session.RoomId == id
                    && (session.Status == ServiceSessionStatus.IN_PROGRESS
                        || (session.Status == ServiceSessionStatus.WAITING
                            && (session.ExpectedFinishAt == null || session.ExpectedFinishAt > now))), ct))
                return Result<RoomResponse>.Conflict("Phòng còn phiên đang thực hiện hoặc còn lịch sử dụng.");

            room.RoomName = request.RoomName ?? room.RoomName;
            // Áp dụng dữ liệu được gửi rồi lưu và xác nhận giao dịch.
            room.RoomType = request.RoomType ?? room.RoomType;
            room.Status = request.Status ?? room.Status;
            room.UpdatedAt = now;
            if (!await TrySaveChangesAsync(ct))
                return DuplicateName();
            await transaction.CommitAsync(ct);
            return Result<RoomResponse>.Success(ToResponse(room));
        }

        // Lưu thay đổi; trả false khi tên phòng vi phạm unique index.
        private async Task<bool> TrySaveChangesAsync(CancellationToken ct)
        {
            try
            {
                await db.SaveChangesAsync(ct);
                return true;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: RoomNameIndex })
            {
                return false;
            }
        }

        private static Result<RoomResponse> DuplicateName()
            => Result<RoomResponse>.Duplicate("roomName", "Tên phòng đã tồn tại.");

        // Chuyển thực thể phòng sang dữ liệu trả về.
        private static RoomResponse ToResponse(Room room) => new(room.Id, room.RoomName, room.RoomType, room.Status);

        // Đọc danh sách phòng trống tại thời điểm được chỉ định.
        public Task<List<RoomResponse>> GetAvailableAtAsync(DateTime nowUtc, CancellationToken ct)
            => QueryAvailabilityAtAsync(nowUtc, available: true, ct);

        // Đọc danh sách phòng không khả dụng tại thời điểm được chỉ định.
        public Task<List<RoomResponse>> GetUnAvailableAtAsync(DateTime nowUtc, CancellationToken ct)
            => QueryAvailabilityAtAsync(nowUtc, available: false, ct);

        // Đọc danh sách phòng trống trong khoảng giờ được chỉ định.
        public Task<List<RoomResponse>> GetAvailableAsync(DateTime startTime, DateTime endTime, CancellationToken ct)
            => QueryAvailabilityInRangeAsync(startTime, endTime, available: true, ct);

        // Đọc danh sách phòng không khả dụng trong khoảng giờ được chỉ định.
        public Task<List<RoomResponse>> GetUnAvailableAsync(DateTime startTime, DateTime endTime, CancellationToken ct)
            => QueryAvailabilityInRangeAsync(startTime, endTime, available: false, ct);

        // Tạo truy vấn xác định các phòng có phiên hoạt động tại một thời điểm.
        private Task<List<RoomResponse>> QueryAvailabilityAtAsync(DateTime nowUtc, bool available, CancellationToken ct)
        {
            // Phiên chiếm phòng tại thời điểm hiện tại gồm phiên IN_PROGRESS hoặc phiên hiệu lực bao phủ nowUtc.
            var occupiedRoomIds = db.ServiceSessions
                .AsNoTracking()
                .Where(s =>
                    (s.Status == ServiceSessionStatus.WAITING || s.Status == ServiceSessionStatus.IN_PROGRESS)
                    && (s.Status == ServiceSessionStatus.IN_PROGRESS
                        || (s.ExpectedStartAt != null
                            && s.ExpectedFinishAt != null
                            && s.ExpectedStartAt <= nowUtc
                            && s.ExpectedFinishAt > nowUtc)))
                .Select(s => s.RoomId);

            return QueryRoomsByOccupancyAsync(occupiedRoomIds, available, ct);
        }

        // Tạo truy vấn xác định các phòng có phiên giao với khoảng thời gian yêu cầu.
        private Task<List<RoomResponse>> QueryAvailabilityInRangeAsync(DateTime startTime, DateTime endTime, bool available, CancellationToken ct)
        {
            // Hai khoảng [ExpectedStartAt, ExpectedFinishAt) và [startTime, endTime) không trùng khi chạm đúng mốc đầu/cuối.
            var occupiedRoomIds = db.ServiceSessions
                .AsNoTracking()
                .Where(s =>
                    (s.Status == ServiceSessionStatus.WAITING || s.Status == ServiceSessionStatus.IN_PROGRESS)
                    && s.ExpectedStartAt != null
                    && s.ExpectedFinishAt != null
                    && s.ExpectedStartAt < endTime
                    && s.ExpectedFinishAt > startTime)
                .Select(s => s.RoomId);

            return QueryRoomsByOccupancyAsync(occupiedRoomIds, available, ct);
        }

        // Đọc các phòng khớp trạng thái và tình trạng có phiên sử dụng.
        private async Task<List<RoomResponse>> QueryRoomsByOccupancyAsync(
            IQueryable<long> occupiedRoomIds,
            bool available,
            CancellationToken ct)
        {
            var query = available
                ? db.Rooms.AsNoTracking().Where(r => r.Status == RoomStatus.AVAILABLE && !occupiedRoomIds.Contains(r.Id))
                : db.Rooms.AsNoTracking().Where(r => r.Status != RoomStatus.AVAILABLE || occupiedRoomIds.Contains(r.Id));

            return await query
                .OrderBy(r => r.Id)
                .Select(r => new RoomResponse(r.Id, r.RoomName, r.RoomType, r.Status))
                .ToListAsync(ct);
        }
    }
}
