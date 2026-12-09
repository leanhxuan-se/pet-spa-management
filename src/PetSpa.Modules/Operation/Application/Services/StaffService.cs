// Xử lý quản lý hồ sơ, quyền và khả năng nhận việc của nhân viên.
using Microsoft.EntityFrameworkCore;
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

namespace PetSpa.Modules.Operation.Application.Services
{
    internal class StaffService(IStaffRepository _staffRepository, OperationDbContext db, IServiceProvider services)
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
        // Tạo và lưu nhân viên.
        public async Task<Result<StaffResponse>> CreateStaffAsync(CreateStaffRequest request, ClaimsPrincipal actor, CancellationToken ct)
        {
            if (!Enum.IsDefined(request.Role) || !Enum.IsDefined(request.Status) ||
                !Enum.IsDefined(request.Gender) || string.IsNullOrWhiteSpace(request.FullName) ||
                string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Position) ||
                !ValidPhone(request.Phone))
                return Result<StaffResponse>.BadRequest("staff", "Thông tin nhân viên không hợp lệ.");
            if (!CanManage(actor, request.Role))
                return Result<StaffResponse>.Forbidden("Không có quyền cấp vai trò nhân viên này.");

            return Result<StaffResponse>.Created(await _staffRepository.CreateAsync(request, ct));
        }

        // Cập nhật dữ liệu được gửi cho nhân viên.
        public Task<Result<StaffResponse>> UpdateStaffAsync(long id, UpdateStaffRequest request, ClaimsPrincipal actor, CancellationToken ct)
        {
            if (!request.HasChanges)
                return Task.FromResult(Result<StaffResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa."));

            if ((request.Role is StaffRole role && !Enum.IsDefined(role)) ||
                (request.Status is StaffStatus status && !Enum.IsDefined(status)) ||
                (request.Phone is not null && !ValidPhone(request.Phone)))
                return Task.FromResult(Result<StaffResponse>.BadRequest("staff", "Thông tin nhân viên không hợp lệ."));

            return ChangeStaffAsync(id, request.Role, request.Status, actor,
                () => _staffRepository.UpdateAsync(id, request, ct), ct);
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
            ClaimsPrincipal actor, Func<Task<StaffResponse?>> save, CancellationToken ct)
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

            // Lưu thay đổi hồ sơ rồi xác nhận giao dịch.
            var updated = await save();
            await transaction.CommitAsync(ct);
            return updated is null
                ? Result<StaffResponse>.NotFound("Không tìm thấy nhân viên với ID đã cho!")
                : Result<StaffResponse>.Success(updated);
        }

        // So sánh quyền của người thao tác với vai trò nhân viên cần quản lý.
        private static bool CanManage(ClaimsPrincipal actor, StaffRole targetRole) =>
            StaffAccountAdministration.CanManageRole(actor.FindFirst(AuthClaimTypes.Role)?.Value,
                targetRole.ToString().ToLowerInvariant());

        // Kiểm tra số điện thoại khi yêu cầu có gửi giá trị.
        private static bool ValidPhone(string? phone) => phone is not null &&
            AccountPhone.Normalize(phone).Length is > 0 and <= 30;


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
