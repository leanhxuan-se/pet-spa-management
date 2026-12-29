// Triển khai các thao tác truy vấn và ghi dữ liệu nhân viên qua EF Core.
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Endpoints.Requests;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Domain;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence.Repositories;

internal class StaffRepository(OperationDbContext db) : IStaffRepository
{
    // Mở giao dịch ghi cho hồ sơ nhân viên.
    public Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct) => db.Database.BeginTransactionAsync(ct);

    // Khóa hàng nhân viên rồi mới đọc (D-28), giữ khóa đến khi giao dịch kết thúc.
    public async Task<StaffResponse?> GetForUpdateAsync(long id, CancellationToken ct)
    {
        await db.LockStaffAsync([id], ct);
        return await GetByIdAsync(id, ct);
    }

    // Đếm phân công còn hiệu lực trên phiên chưa xong, và ca đang làm hoặc đã lên lịch từ `today` trở đi.
    public async Task<(int Assignments, int Shifts)> CountPendingWorkAsync(long staffId, DateOnly today, CancellationToken ct)
    {
        // 1. Đếm phân công chưa thu hồi trên phiên đang chờ hoặc đang làm.
        var assignments = await db.StaffAssignments.AsNoTracking().CountAsync(assignment =>
            assignment.StaffId == staffId && assignment.RevokedAt == null
            && (assignment.ServiceSession.Status == ServiceSessionStatus.WAITING
                || assignment.ServiceSession.Status == ServiceSessionStatus.IN_PROGRESS), ct);

        // 2. Đếm ca đang làm và ca đã lên lịch từ hôm nay trở đi.
        var shifts = await db.StaffShifts.AsNoTracking().CountAsync(shift =>
            shift.StaffId == staffId
            && (shift.Status == StaffShiftStatus.WORKING
                || (shift.Status == StaffShiftStatus.SCHEDULED && shift.ShiftDate >= today)), ct);

        return (assignments, shifts);
    }

    // Đọc một trang nhân viên theo mã tăng dần; đọc thêm một người để biết còn trang sau.
    public Task<List<StaffResponse>> GetPageAsync(PageWindow window, CancellationToken ct)
        => db.Staffs
            .AsNoTracking()
            .OrderBy(st => st.Id)
            .Skip(window.Skip).Take(window.Take)
            .ProjectToType<StaffResponse>()
            .ToListAsync(ct);
    // Đọc nhân viên theo mã và trả kết quả tìm thấy.
    public async Task<StaffResponse?> GetByIdAsync(long id, CancellationToken ct)
    {
        var staff = await db.Staffs
            .AsNoTracking()
            .Where(st => st.Id == id)
            .ProjectToType<StaffResponse>()
            .FirstOrDefaultAsync(ct);
        return staff;
    }
    // Tạo và lưu nhân viên.
    public async Task<StaffResponse> CreateAsync(CreateStaffRequest request, CancellationToken ct)
    {
        // Chuẩn hóa dữ liệu yêu cầu và khởi tạo hồ sơ nhân viên.
        var staff = new Staff
        {
            FullName = request.FullName.Trim(),
            Gender = request.Gender,
            DateOfBirth = request.DateOfBirth,
            Email = request.Email.Trim(),
            Phone = AccountPhone.Normalize(request.Phone),
            Position = request.Position.Trim(),
            Role = request.Role,
            HiredDate = request.HiredDate,
            AvatarUrl = request.AvatarUrl,
            Note = request.Note,
            Status = request.Status
        };

        // Lưu hồ sơ và chuyển sang dữ liệu phản hồi.
        db.Staffs.Add(staff);
        await db.SaveChangesAsync(ct);
        return staff.Adapt<StaffResponse>();
    }
    // Cập nhật dữ liệu được gửi cho nhân viên.
    public async Task<StaffResponse?> UpdateAsync(long id, UpdateStaffRequest request, CancellationToken ct)
    {
        // Tìm hồ sơ nhân viên cần sửa.
        var staff = await db.Staffs.Where(x => x.Id == id).FirstOrDefaultAsync(ct);
        if (staff is null)
            return null;
        // Áp dụng các trường được gửi và cập nhật dấu quyền khi cần.
        staff.FullName = request.FullName?.Trim() ?? staff.FullName;
        staff.Gender = request.Gender ?? staff.Gender;
        staff.DateOfBirth = request.DateOfBirth ?? staff.DateOfBirth;
        staff.Email = request.Email?.Trim() ?? staff.Email;
        staff.Phone = request.Phone is null ? staff.Phone : AccountPhone.Normalize(request.Phone);
        staff.Position = request.Position?.Trim() ?? staff.Position;
        staff.HiredDate = request.HiredDate ?? staff.HiredDate;
        staff.AvatarUrl = request.AvatarUrl ?? staff.AvatarUrl;
        staff.Note = request.HasNote ? request.Note : staff.Note;
        UpdateAccess(staff, request.Role ?? staff.Role, request.Status ?? staff.Status);
        staff.UpdatedAt = DateTime.UtcNow;
        // Lưu hồ sơ đã cập nhật và tạo phản hồi.
        await db.SaveChangesAsync(ct);
        return staff.Adapt<StaffResponse>();
    }
    // Chuyển nhân viên sang không hoạt động và cập nhật dấu quyền.
    public async Task<StaffResponse?> DeleteAsync(long id, CancellationToken ct)
    {
        // Tìm hồ sơ nhân viên cần vô hiệu hóa.
        var staff = await db.Staffs.Where(x => x.Id == id).FirstOrDefaultAsync(ct);
        if (staff is null)
            return null;
        // Chuyển hồ sơ sang không hoạt động và cập nhật dấu quyền.
        UpdateAccess(staff, staff.Role, StaffStatus.INACTIVE);
        await db.SaveChangesAsync(ct);
        return staff.Adapt<StaffResponse>();
    }

    // Đổi vai trò hoặc trạng thái và làm mới dấu quyền để vô hiệu hóa quyền cũ.
    private static void UpdateAccess(Staff staff, StaffRole role, StaffStatus status)
    {
        // Giữ dấu quyền hiện tại nếu vai trò và trạng thái không đổi.
        if (staff.Role == role && staff.Status == status)
            return;

        // Cập nhật thông tin quyền và tạo dấu mới.
        staff.Role = role;
        staff.Status = status;
        staff.AccessStamp = Guid.NewGuid();
        staff.UpdatedAt = DateTime.UtcNow;
    }

    // Tìm nhân viên bận theo phân công hoặc rảnh theo ca làm và phân công.
    public Task<List<StaffResponse>> GetAvailabilityAsync(
        DateTime startUtc, DateTime? endUtc, bool available, CancellationToken ct)
    {
        // Xác định nhân viên bận từ các phân công còn hiệu lực.
        var assignments = db.StaffAssignments.Where(assignment => assignment.RevokedAt == null
            && (assignment.ServiceSession.Status == ServiceSessionStatus.WAITING
                || assignment.ServiceSession.Status == ServiceSessionStatus.IN_PROGRESS));
        var busyIds = endUtc is { } end
            ? assignments.Where(assignment => assignment.ServiceSession.ExpectedStartAt < end
                && assignment.ServiceSession.ExpectedFinishAt > startUtc).Select(assignment => assignment.StaffId)
            : assignments.Where(assignment => assignment.ServiceSession.Status == ServiceSessionStatus.IN_PROGRESS
                || (assignment.ServiceSession.ExpectedStartAt <= startUtc
                    && assignment.ServiceSession.ExpectedFinishAt > startUtc)).Select(assignment => assignment.StaffId);

        // Trả danh sách bận hoặc tiếp tục kiểm tra ca làm cho danh sách rảnh.
        // Chỉ nhân viên thực hiện dịch vụ (STAFF) mới nằm trong danh sách rảnh/bận.
        var staff = db.Staffs.AsNoTracking()
            .Where(person => person.Status == StaffStatus.ACTIVE && person.Role == StaffRole.STAFF);
        if (!available)
            return staff.Where(person => busyIds.Contains(person.Id)).OrderBy(person => person.Id)
                .ProjectToType<StaffResponse>().ToListAsync(ct);

        // Lọc nhân viên có ca bao phủ thời điểm hoặc khoảng giờ và không bận.
        var shifts = db.StaffShifts.Where(shift => shift.Status == StaffShiftStatus.WORKING);
        if (endUtc is { } endOfRange)
        {
            var date = BusinessTime.DateOf(startUtc);
            if (date != BusinessTime.DateOf(endOfRange))
                return Task.FromResult(new List<StaffResponse>());

            var startTime = BusinessTime.TimeOf(startUtc);
            var endTime = BusinessTime.TimeOf(endOfRange);
            shifts = db.StaffShifts.Where(shift =>
                (shift.Status == StaffShiftStatus.SCHEDULED || shift.Status == StaffShiftStatus.WORKING)
                && shift.ShiftDate == date && shift.StartTime <= startTime && shift.EndTime >= endTime);
        }

        return staff.Where(person => !busyIds.Contains(person.Id) && shifts.Any(shift => shift.StaffId == person.Id))
            .OrderBy(person => person.Id).ProjectToType<StaffResponse>().ToListAsync(ct);
    }
}
