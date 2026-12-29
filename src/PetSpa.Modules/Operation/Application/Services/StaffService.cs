// Xử lý quản lý hồ sơ, quyền và khả năng nhận việc của nhân viên.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
    // accountGuard do module Auth cung cấp: kiểm tra lại phiên đăng nhập của người thao tác
    // và bảo đảm hệ thống luôn còn ít nhất một admin đăng nhập được.
    internal class StaffService(IStaffRepository staffRepository, OperationDbContext db,
        IStaffAccountGuard accountGuard, IAccountLoginPhones loginPhones)
    {
        // Đọc danh sách hồ sơ nhân viên theo quyền quản lý.
        public async Task<Result<CursorPage<StaffResponse>>> GetStaffsAsync(
            PageWindow window, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // 1. Kiểm tra quyền quản lý nhân viên.
            if (!currentUser.CanManageStaff())
                return Result<CursorPage<StaffResponse>>.Forbidden("Chỉ quản lý và quản trị viên được xem danh sách nhân viên.");

            // 2. Đọc trang hồ sơ; trang rỗng vẫn là kết quả hợp lệ (200 với items rỗng).
            var staffs = await staffRepository.GetPageAsync(window, ct);
            return Result<CursorPage<StaffResponse>>.Success(CursorPaging.ToPage(staffs, window));
        }

        // Đọc hồ sơ nhân viên theo mã.
        public async Task<Result<StaffResponse>> GetStaffByIdAsync(long id, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // 1. Kiểm tra quyền quản lý nhân viên.
            if (!currentUser.CanManageStaff())
                return Result<StaffResponse>.Forbidden("Chỉ quản lý và quản trị viên được xem hồ sơ nhân viên.");

            // 2. Tra hồ sơ theo mã.
            var staff = await staffRepository.GetByIdAsync(id, ct);
            if (staff is null)
                return Result<StaffResponse>.NotFound("Không tìm thấy nhân viên với ID đã cho!");

            return Result<StaffResponse>.Success(staff);
        }

        // Đọc hồ sơ của chính nhân sự đang đăng nhập (mọi role nhân sự, không cần quyền quản lý).
        public async Task<Result<StaffResponse>> GetMyProfileAsync(ClaimsPrincipal currentUser, CancellationToken ct)
        {
            var staffId = currentUser.GetStaffId();
            if (!currentUser.HasStaffRole() || staffId is null)
                return Result<StaffResponse>.Forbidden("Chỉ tài khoản nhân sự mới xem được hồ sơ của mình.");

            var staff = await staffRepository.GetByIdAsync(staffId.Value, ct);
            if (staff is null)
                return Result<StaffResponse>.NotFound("Không tìm thấy hồ sơ nhân viên.");

            return Result<StaffResponse>.Success(staff);
        }

        // Nhân sự tự sửa hồ sơ của mình; role, trạng thái và chức vụ chỉ quản lý/admin đổi được qua PATCH /api/staff/{id}.
        public async Task<Result<StaffResponse>> UpdateMyProfileAsync(
            UpdateMyProfileRequest request, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // 1. Chỉ tài khoản nhân sự, và body phải có ít nhất một trường.
            var staffId = currentUser.GetStaffId();
            if (!currentUser.HasStaffRole() || staffId is null)
                return Result<StaffResponse>.Forbidden("Chỉ tài khoản nhân sự mới sửa được hồ sơ của mình.");
            if (!request.HasChanges)
                return Result<StaffResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa.");

            // 2. Mở giao dịch: hồ sơ (Operation) và số đăng nhập (Auth) phải đổi cùng nhau để hai số không lệch.
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // 3. Hồ sơ phải tồn tại và còn hoạt động.
            var current = await staffRepository.GetByIdAsync(staffId.Value, ct);
            if (current is null)
                return Result<StaffResponse>.NotFound("Không tìm thấy hồ sơ nhân viên.");
            if (current.Status != StaffStatus.ACTIVE)
                return Result<StaffResponse>.Forbidden("Hồ sơ không còn hoạt động.");

            // 4. Chỉ chép các trường cá nhân sang yêu cầu cập nhật (không có role, trạng thái).
            var changes = new UpdateStaffRequest
            {
                FullName = request.FullName,
                Gender = request.Gender,
                DateOfBirth = request.DateOfBirth,
                Email = request.Email,
                Phone = request.Phone,
                AvatarUrl = request.AvatarUrl
            };
            var updated = await staffRepository.UpdateAsync(staffId.Value, changes, ct);
            if (updated is null)
                return Result<StaffResponse>.NotFound("Không tìm thấy hồ sơ nhân viên.");

            // 5. D-17: số điện thoại hồ sơ cũng là số đăng nhập, nên đổi số đăng nhập theo.
            if (request.Phone is not null)
            {
                var changed = await loginPhones.TryChangeForStaffAsync(
                    staffId.Value, updated.Phone, transaction.GetDbTransaction(), ct);
                if (!changed)
                    return Result<StaffResponse>.Duplicate("phone", "Số điện thoại đang là số đăng nhập của tài khoản khác.");
            }

            // 6. Xác nhận giao dịch.
            await transaction.CommitAsync(ct);
            return Result<StaffResponse>.Success(updated);
        }

        // Tạo và lưu nhân viên.
        public async Task<Result<StaffResponse>> CreateStaffAsync(CreateStaffRequest request, ClaimsPrincipal actor, CancellationToken ct)
        {
            // Dữ liệu đầu vào đã được kiểm tra ở endpoint bằng CreateStaffRequestValidator.
            // Người thao tác chỉ được tạo nhân viên có vai trò thấp hơn mình.
            if (!CanManage(actor, request.Role))
                return Result<StaffResponse>.Forbidden("Không có quyền cấp vai trò nhân viên này.");

            var created = await staffRepository.CreateAsync(request, ct);
            return Result<StaffResponse>.Created(created);
        }

        // Cập nhật dữ liệu được gửi cho nhân viên.
        public Task<Result<StaffResponse>> UpdateStaffAsync(long id, UpdateStaffRequest request, ClaimsPrincipal actor, CancellationToken ct)
        {
            if (!request.HasChanges)
                return Task.FromResult(Result<StaffResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa."));

            // Từng trường đã được kiểm tra ở endpoint bằng UpdateStaffRequestValidator.
            // Phần kiểm tra quyền dùng chung với DeleteStaffAsync nằm ở ChangeStaffAsync;
            // `save` là hàm sẽ được gọi để lưu sau khi mọi kiểm tra đã qua.
            return ChangeStaffAsync(id, request.Role, request.Status, actor,
                save: () => staffRepository.UpdateAsync(id, request, ct), ct, phoneChanged: request.Phone is not null);
        }

        // Vô hiệu hóa nhân viên (chuyển sang INACTIVE, không xóa khỏi DB).
        public async Task<Result<StaffResponse>> DeleteStaffAsync(long id, ClaimsPrincipal actor, CancellationToken ct)
        {
            var result = await ChangeStaffAsync(id, null, StaffStatus.INACTIVE, actor,
                save: () => staffRepository.DeleteAsync(id, ct), ct);

            // DELETE thành công trả 204 không có body.
            if (result.Status == ResultStatus.Success)
                return Result<StaffResponse>.NoContent();
            return result;
        }

        // Kiểm tra quyền và các quy tắc nghiệp vụ, rồi gọi `save` để lưu thay đổi nhân viên trong một giao dịch.
        // role/status: giá trị mới mà yêu cầu muốn gán (null = không đổi).
        private async Task<Result<StaffResponse>> ChangeStaffAsync(long id, StaffRole? role, StaffStatus? status,
            ClaimsPrincipal actor, Func<Task<StaffResponse?>> save, CancellationToken ct, bool phoneChanged = false)
        {
            // 1. Người thao tác phải quản lý được nhân viên, và được gán vai trò mới (nếu có).
            var canAssignRole = role is null || CanManage(actor, role.Value);
            if (!actor.CanManageStaff() || !canAssignRole)
                return Result<StaffResponse>.Forbidden("Không có quyền thay đổi hồ sơ nhân viên này.");

            // 2. Mở giao dịch rồi kiểm tra lại phiên đăng nhập của người thao tác (tài khoản có thể vừa bị khóa).
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            if (!await accountGuard.CanActAsync(actor, ct))
                return Result<StaffResponse>.Forbidden("Không còn quyền thay đổi hồ sơ nhân viên.");

            // 3. Khóa và đọc hồ sơ đích (D-28); người thao tác phải quản lý được vai trò hiện tại của người đó.
            await db.LockStaffAsync([id], ct);
            var staff = await staffRepository.GetByIdAsync(id, ct);
            if (staff is null)
                return Result<StaffResponse>.NotFound("Không tìm thấy nhân viên với ID đã cho!");
            if (!CanManage(actor, staff.Role))
                return Result<StaffResponse>.Forbidden("Không có quyền thay đổi hồ sơ nhân viên này.");

            // 4. Admin đang hoạt động bị vô hiệu hóa hoặc bị hạ vai trò: phải còn admin khác đăng nhập được.
            var isActiveAdmin = staff.Role == StaffRole.ADMIN && staff.Status == StaffStatus.ACTIVE;
            var losesAdminAccess = status == StaffStatus.INACTIVE || (role.HasValue && role.Value != StaffRole.ADMIN);
            if (isActiveAdmin && losesAdminAccess
                && !await accountGuard.CanDeactivateAdminAsync(id, transaction.GetDbTransaction(), ct))
                return Result<StaffResponse>.Conflict("Cần giữ ít nhất một tài khoản admin có thể đăng nhập.");

            // 5. D-13: không vô hiệu hóa nhân viên còn phân công hoặc ca làm chưa xong.
            if (status == StaffStatus.INACTIVE && staff.Status == StaffStatus.ACTIVE)
            {
                var pendingWork = await FindPendingWorkAsync(id, ct);
                if (pendingWork is not null)
                    return Result<StaffResponse>.Conflict(pendingWork);
            }

            // 6. Lưu thay đổi hồ sơ.
            var updated = await save();
            if (updated is null)
            {
                // Không commit: giao dịch tự quay lui khi kết thúc hàm.
                return Result<StaffResponse>.NotFound("Không tìm thấy nhân viên với ID đã cho!");
            }

            // 7. D-17: nhân viên đăng nhập bằng số điện thoại hồ sơ nên số đăng nhập phải đổi theo.
            if (phoneChanged)
            {
                var changed = await loginPhones.TryChangeForStaffAsync(id, updated.Phone, transaction.GetDbTransaction(), ct);
                if (!changed)
                    return Result<StaffResponse>.Duplicate("phone", "Số điện thoại đang là số đăng nhập của tài khoản khác.");
            }

            // 8. Xác nhận giao dịch.
            await transaction.CommitAsync(ct);
            return Result<StaffResponse>.Success(updated);
        }

        // Mô tả việc còn dang dở của nhân viên: phân công còn hiệu lực trên phiên chưa xong,
        // ca đang làm, hoặc ca đã lên lịch từ hôm nay (giờ Việt Nam) trở đi. Trả null nếu không còn gì.
        private async Task<string?> FindPendingWorkAsync(long staffId, CancellationToken ct)
        {
            var today = BusinessTime.Today;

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

            if (assignments == 0 && shifts == 0)
                return null;

            return $"Nhân viên còn {assignments} phân công chưa xong và {shifts} ca làm chưa kết thúc. "
                + "Hãy đổi người cho các phiên và hủy hoặc kết thúc các ca trước khi vô hiệu hóa.";
        }

        // So sánh quyền của người thao tác với vai trò nhân viên cần quản lý.
        private static bool CanManage(ClaimsPrincipal actor, StaffRole targetRole)
        {
            var actorRole = actor.FindFirst(AuthClaimTypes.Role)?.Value;
            var target = targetRole.ToString().ToLowerInvariant();
            return StaffAccountAdministration.CanManageRole(actorRole, target);
        }

        // Kiểm tra quyền và khoảng giờ, sau đó tra nhân viên theo mức độ khả dụng.
        public async Task<Result<List<StaffResponse>>> GetAvailabilityAsync(
            DateTime? startTime, DateTime? endTime, bool available, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // 1. Kiểm tra quyền điều phối để tra khả dụng.
            if (!currentUser.CanManageOperations())
                return Result<List<StaffResponse>>.Forbidden("Chỉ nhân sự điều phối mới được tra cứu nhân viên.");

            // 2. Phải gửi cả hai mốc hoặc bỏ trống cả hai.
            if (startTime.HasValue != endTime.HasValue)
                return Result<List<StaffResponse>>.BadRequest("time", "Cần truyền cả startTime và endTime hoặc bỏ trống cả hai.");

            // 3. Chuẩn hóa về UTC; không gửi mốc thì tra tại thời điểm hiện tại (endUtc = null).
            var startUtc = DateTime.UtcNow;
            DateTime? endUtc = null;
            if (startTime.HasValue && endTime.HasValue)
            {
                startUtc = UtcTime.Normalize(startTime.Value);
                endUtc = UtcTime.Normalize(endTime.Value);
                if (startUtc >= endUtc.Value)
                    return Result<List<StaffResponse>>.BadRequest("time", "Thời gian bắt đầu phải nhỏ hơn thời gian kết thúc.");
            }

            // 4. Truy vấn danh sách nhân viên rảnh hoặc bận.
            var staff = await staffRepository.GetAvailabilityAsync(startUtc, endUtc, available, ct);
            return Result<List<StaffResponse>>.Success(staff);
        }
    }
}
