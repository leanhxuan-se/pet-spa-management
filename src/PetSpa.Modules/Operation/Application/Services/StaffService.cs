// Xử lý quản lý hồ sơ, quyền và khả năng nhận việc của nhân viên.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Infrastructure.Persistence;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using System.Security.Claims;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.SharedKernel.Http;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Application.Services
{
    internal class StaffService(IStaffRepository _staffRepository, OperationDbContext db, IServiceProvider services,
        IAccountLoginPhones loginPhones)
    {
        // Đọc danh sách hồ sơ nhân viên theo quyền quản lý.
        public async Task<Result<CursorPage<StaffResponse>>> GetStaffsAsync(
            PageWindow window, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // Kiểm tra quyền quản lý nhân viên.
            if (!currentUser.CanManageStaff())
                return Result<CursorPage<StaffResponse>>.Forbidden("Chỉ quản lý và quản trị viên được xem danh sách nhân viên.");

            // Trang rỗng vẫn là kết quả hợp lệ (200 với items rỗng).
            var staffs = await _staffRepository.GetPageAsync(window, ct);
            return Result<CursorPage<StaffResponse>>.Success(CursorPaging.ToPage(staffs, window));
        }
        // Đọc hồ sơ nhân viên theo mã.
        public async Task<Result<StaffResponse>> GetStaffByIdAsync(long id, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // Kiểm tra quyền quản lý nhân viên.
            if (!currentUser.CanManageStaff())
            {
                return Result<StaffResponse>.BadRequest("message", "khách hàng, staff và receptionist không có quyền xem thông tin phòng ");
            }
            // Tra hồ sơ theo mã và trả lỗi nếu không tìm thấy.
            var staff = await _staffRepository.GetByIdAsync(id, ct);
            if (staff is null)
            {
                return Result<StaffResponse>.NotFound("Không tìm thấy nhân viên với ID đã cho!");
            }
            return Result<StaffResponse>.Success(staff);
        }
        // Đọc hồ sơ của chính nhân sự đang đăng nhập (mọi role nhân sự, không cần quyền quản lý).
        public async Task<Result<StaffResponse>> GetMyProfileAsync(ClaimsPrincipal currentUser, CancellationToken ct)
        {
            if (!currentUser.HasStaffRole() || currentUser.GetStaffId() is not { } staffId)
                return Result<StaffResponse>.Forbidden("Chỉ tài khoản nhân sự mới xem được hồ sơ của mình.");

            var staff = await _staffRepository.GetByIdAsync(staffId, ct);
            return staff is null
                ? Result<StaffResponse>.NotFound("Không tìm thấy hồ sơ nhân viên.")
                : Result<StaffResponse>.Success(staff);
        }

        // Nhân sự tự sửa hồ sơ của mình; role, trạng thái và chức vụ chỉ quản lý/admin đổi được qua PATCH /api/staff/{id}.
        public async Task<Result<StaffResponse>> UpdateMyProfileAsync(
            UpdateMyProfileRequest request, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            if (!currentUser.HasStaffRole() || currentUser.GetStaffId() is not { } staffId)
                return Result<StaffResponse>.Forbidden("Chỉ tài khoản nhân sự mới sửa được hồ sơ của mình.");
            if (!request.HasChanges)
                return Result<StaffResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa.");

            // Dùng cùng khóa giao dịch với Auth để đổi số điện thoại không lệch số đăng nhập (BR-TX-07).
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({StaffAccountAdministration.AdvisoryLockKey})", ct);

            var current = await _staffRepository.GetByIdAsync(staffId, ct);
            if (current is null)
                return Result<StaffResponse>.NotFound("Không tìm thấy hồ sơ nhân viên.");
            if (current.Status != StaffStatus.ACTIVE)
                return Result<StaffResponse>.Forbidden("Hồ sơ không còn hoạt động.");

            var updated = await _staffRepository.UpdateAsync(staffId, new UpdateStaffRequest
            {
                FullName = request.FullName,
                Gender = request.Gender,
                DateOfBirth = request.DateOfBirth,
                Email = request.Email,
                Phone = request.Phone,
                AvatarUrl = request.AvatarUrl
            }, ct);
            if (updated is null)
                return Result<StaffResponse>.NotFound("Không tìm thấy hồ sơ nhân viên.");

            // D-17: số điện thoại hồ sơ cũng là số đăng nhập.
            if (request.Phone is not null &&
                !await loginPhones.TryChangeForStaffAsync(staffId, updated.Phone, transaction.GetDbTransaction(), ct))
                return Result<StaffResponse>.Duplicate("phone", "Số điện thoại đang là số đăng nhập của tài khoản khác.");

            await transaction.CommitAsync(ct);
            return Result<StaffResponse>.Success(updated);
        }

        // Tạo và lưu nhân viên.
        public async Task<Result<StaffResponse>> CreateStaffAsync(CreateStaffRequest request, ClaimsPrincipal actor, CancellationToken ct)
        {
            // Dữ liệu đầu vào đã được kiểm tra ở endpoint bằng CreateStaffRequestValidator.
            if (!CanManage(actor, request.Role))
                return Result<StaffResponse>.Forbidden("Không có quyền cấp vai trò nhân viên này.");

            return Result<StaffResponse>.Created(await _staffRepository.CreateAsync(request, ct));
        }

        // Cập nhật dữ liệu được gửi cho nhân viên.
        public Task<Result<StaffResponse>> UpdateStaffAsync(long id, UpdateStaffRequest request, ClaimsPrincipal actor, CancellationToken ct)
        {
            if (!request.HasChanges)
                return Task.FromResult(Result<StaffResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa."));

            // Từng trường đã được kiểm tra ở endpoint bằng UpdateStaffRequestValidator.
            return ChangeStaffAsync(id, request.Role, request.Status, actor,
                () => _staffRepository.UpdateAsync(id, request, ct), ct, phoneChanged: request.Phone is not null);
        }

        // Yêu cầu chuyển sang không hoạt động cho nhân viên.
        public async Task<Result<StaffResponse>> DeleteStaffAsync(long id, ClaimsPrincipal actor, CancellationToken ct)
        {
            var result = await ChangeStaffAsync(id, null, StaffStatus.INACTIVE, actor,
                () => _staffRepository.DeleteAsync(id, ct), ct);
            return result.Status == ResultStatus.Success ? Result<StaffResponse>.NoContent() : result;
        }

        // Kiểm tra quyền và lưu thay đổi nhân viên dưới khóa giao dịch dùng chung với Auth.
        private async Task<Result<StaffResponse>> ChangeStaffAsync(long id, StaffRole? role, StaffStatus? status,
            ClaimsPrincipal actor, Func<Task<StaffResponse?>> save, CancellationToken ct, bool phoneChanged = false)
        {
            // Kiểm tra quyền và vai trò mà yêu cầu muốn gán.
            if (!actor.CanManageStaff() || (role.HasValue && !CanManage(actor, role.Value)))
                return Result<StaffResponse>.Forbidden("Không có quyền thay đổi hồ sơ nhân viên này.");

            // Giữ khóa dùng chung với Auth trước khi kiểm tra lại quyền và đọc hồ sơ.
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({StaffAccountAdministration.AdvisoryLockKey})", ct);
            var guard = services.GetRequiredService<IStaffAccountGuard>();
            if (!await guard.CanActAsync(actor, ct))
                return Result<StaffResponse>.Forbidden("Không còn quyền thay đổi hồ sơ nhân viên.");

            var staff = await _staffRepository.GetByIdAsync(id, ct);
            if (staff is null)
                return Result<StaffResponse>.NotFound("Không tìm thấy nhân viên với ID đã cho!");
            if (!CanManage(actor, staff.Role))
                return Result<StaffResponse>.Forbidden("Không có quyền thay đổi hồ sơ nhân viên này.");

            // Kiểm tra hệ thống còn quản trị viên hoạt động sau thay đổi.
            if (staff is { Role: StaffRole.ADMIN, Status: StaffStatus.ACTIVE } &&
                (status == StaffStatus.INACTIVE || role is not (null or StaffRole.ADMIN)) &&
                !await guard.CanDeactivateAdminAsync(id, ct))
                return Result<StaffResponse>.Conflict("Cần giữ ít nhất một tài khoản admin có thể đăng nhập.");

            // D-13: chặn vô hiệu hóa khi nhân viên còn phân công hoặc ca làm chưa xong.
            if (status == StaffStatus.INACTIVE && staff.Status == StaffStatus.ACTIVE &&
                await FindPendingWorkAsync(id, ct) is { } pendingWork)
                return Result<StaffResponse>.Conflict(pendingWork);

            // Lưu thay đổi hồ sơ rồi xác nhận giao dịch.
            var updated = await save();
            // D-17: nhân viên đăng nhập bằng số điện thoại hồ sơ nên số đăng nhập phải đổi theo.
            if (phoneChanged && updated is not null &&
                !await loginPhones.TryChangeForStaffAsync(id, updated.Phone, transaction.GetDbTransaction(), ct))
                return Result<StaffResponse>.Duplicate("phone", "Số điện thoại đang là số đăng nhập của tài khoản khác.");
            await transaction.CommitAsync(ct);
            return updated is null
                ? Result<StaffResponse>.NotFound("Không tìm thấy nhân viên với ID đã cho!")
                : Result<StaffResponse>.Success(updated);
        }

        // Mô tả việc còn dang dở của nhân viên: phân công còn hiệu lực trên phiên chưa xong,
        // ca đang làm, hoặc ca đã lên lịch từ hôm nay (giờ Việt Nam) trở đi. Trả null nếu không còn gì.
        private async Task<string?> FindPendingWorkAsync(long staffId, CancellationToken ct)
        {
            var today = BusinessTime.Today;
            var assignments = await db.StaffAssignments.AsNoTracking().CountAsync(assignment =>
                assignment.StaffId == staffId && assignment.RevokedAt == null
                && (assignment.ServiceSession.Status == ServiceSessionStatus.WAITING
                    || assignment.ServiceSession.Status == ServiceSessionStatus.IN_PROGRESS), ct);
            var shifts = await db.StaffShifts.AsNoTracking().CountAsync(shift =>
                shift.StaffId == staffId
                && (shift.Status == StaffShiftStatus.WORKING
                    || (shift.Status == StaffShiftStatus.SCHEDULED && shift.ShiftDate >= today)), ct);

            if (assignments == 0 && shifts == 0)
                return null;

            return $"Nhân viên còn {assignments} phân công chưa xong và {shifts} ca làm chưa kết thúc. "
                + "Hãy đổi người cho các phiên và hủy hoặc kết thúc các ca trước khi vô hiệu hóa.";
        }

        // So sánh quyền của người thao tác với vai trò nhân viên cần quản lý.
        private static bool CanManage(ClaimsPrincipal actor, StaffRole targetRole) =>
            StaffAccountAdministration.CanManageRole(actor.FindFirst(AuthClaimTypes.Role)?.Value,
                targetRole.ToString().ToLowerInvariant());

        // Kiểm tra quyền và khoảng giờ, sau đó tra nhân viên theo mức độ khả dụng.
        public async Task<Result<List<StaffResponse>>> GetAvailabilityAsync(
            DateTime? startTime, DateTime? endTime, bool available, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // Kiểm tra quyền điều phối để tra khả dụng.
            if (!currentUser.CanManageOperations())
                return Result<List<StaffResponse>>.Forbidden("Chỉ nhân sự điều phối mới được tra cứu nhân viên.");

            // Kiểm tra cặp thời điểm rồi chuẩn hóa về UTC.
            if (startTime.HasValue != endTime.HasValue)
                return Result<List<StaffResponse>>.BadRequest("time", "Cần truyền cả startTime và endTime hoặc bỏ trống cả hai.");

            var startUtc = startTime.HasValue ? NormalizeUtc(startTime.Value) : DateTime.UtcNow;
            DateTime? endUtc = endTime.HasValue ? NormalizeUtc(endTime.Value) : null;
            if (startUtc >= endUtc)
                return Result<List<StaffResponse>>.BadRequest("time", "Thời gian bắt đầu phải nhỏ hơn thời gian kết thúc.");

            // Truy vấn danh sách nhân viên rảnh hoặc bận.
            return Result<List<StaffResponse>>.Success(
                await _staffRepository.GetAvailabilityAsync(startUtc, endUtc, available, ct));
        }

        // Đưa thời điểm về UTC để so sánh và lưu thống nhất.
        private static DateTime NormalizeUtc(DateTime value)
            => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
