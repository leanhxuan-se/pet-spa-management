// Xử lý gửi nhắc việc, quản lý thông báo phân công và trạng thái đã đọc.
using System.Globalization;
using System.Security.Claims;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Application.Services
{
    // Xử lý tạo thông báo giao việc/đổi người/nhắc việc, tải thông báo và đánh dấu đã đọc.
    internal class StaffNotificationService(IStaffNotificationRepository notificationRepository)
    {
        private const int MaxIdempotencyKeyLength = 100;
        private const int DefaultPageSize = 50;
        private const int MaxPageSize = 100;

        // Nghiệp vụ nội bộ tạo đúng 1 thông báo chưa đọc gắn khóa chống trùng; tham gia cùng transaction hiện tại nếu có.
        public async Task<StaffNotification> CreateAssignmentNotificationAsync(
            long serviceSessionId,
            long staffAssignmentId,
            string roomName,
            DateTime? expectedStartAt,
            StaffNotificationType type,
            string? idempotencyKey,
            CancellationToken ct)
        {
            // Tạo tiêu đề và nội dung nhắc tới phiên và phòng.
            var (title, message) = BuildNotificationContent(serviceSessionId, roomName, expectedStartAt, type);

            var notification = new StaffNotification
            {
                StaffAssignmentId = staffAssignmentId,
                Type = type,
                Title = title,
                Message = message,
                IsRead = false,
                ReadAt = null,
                IdempotencyKey = idempotencyKey,
                CreatedAt = DateTime.UtcNow
            };

            // Lưu bản ghi chưa đọc gắn với phân công.
            await notificationRepository.AddAsync(notification, ct);
            await notificationRepository.SaveChangesAsync(ct);

            return notification;
        }

        // OPS-07C: Gửi nhắc việc thủ công cho một phân công còn hiệu lực trên phiên WAITING.
        public async Task<Result<StaffNotificationResponse>> SendReminderAsync(
            long serviceSessionId,
            RemindAssignmentRequest? request,
            string? idempotencyKeyHeader,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Chỉ quầy (lễ tân, quản lý) được nhắc việc; nhân viên chỉ nhận thông báo.
            if (!currentUser.CanManageOperations())
                return Result<StaffNotificationResponse>.Forbidden("Chỉ lễ tân và quản lý mới có quyền gửi nhắc việc.");

            // 2. Validate tham số đầu vào và độ dài khóa chống lặp tùy chọn.
            if (serviceSessionId <= 0)
                return Result<StaffNotificationResponse>.BadRequest("id", "Mã phiên dịch vụ phải lớn hơn 0.");

            if (request is null || request.AssignmentId <= 0)
                return Result<StaffNotificationResponse>.BadRequest("assignmentId", "Mã phân công phải lớn hơn 0.");

            var trimmedKey = string.IsNullOrWhiteSpace(idempotencyKeyHeader) ? null : idempotencyKeyHeader.Trim();
            if (trimmedKey is { Length: > MaxIdempotencyKeyLength })
                return Result<StaffNotificationResponse>.BadRequest("idempotencyKey", $"Header Idempotency-Key không được vượt quá {MaxIdempotencyKeyLength} ký tự.");

            // 3. Đọc thông tin phiên dịch vụ kèm các phân công để kiểm tra quyền và người nhận.
            var session = await notificationRepository.GetSessionWithAssignmentsAsync(serviceSessionId, ct);
            if (session is null)
                return Result<StaffNotificationResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            // 4. Quyền đã kiểm tra ở bước 1.
            // 5. Kiểm tra trạng thái phiên: chỉ cho phép nhắc việc khi phiên còn ở trạng thái WAITING.
            if (session.Status != ServiceSessionStatus.WAITING)
                return Result<StaffNotificationResponse>.Conflict($"Chỉ có thể gửi nhắc việc khi phiên đang ở trạng thái WAITING (trạng thái hiện tại: {session.Status}).");

            // 6. Tìm đúng phân công thuộc phiên và kiểm tra còn hiệu lực (server tự xác định người nhận từ assignment.StaffId).
            var assignment = session.StaffAssignments.FirstOrDefault(sa => sa.Id == request.AssignmentId);
            if (assignment is null)
                return Result<StaffNotificationResponse>.NotFound("Không tìm thấy phân công thuộc phiên dịch vụ này.");

            if (!assignment.IsActive)
                return Result<StaffNotificationResponse>.Conflict("Phân công đã bị thu hồi hoặc thay thế, không thể gửi nhắc việc.");

            // 7. Kiểm tra Idempotency-Key nếu client gửi lại cùng một lần nhấn nhắc việc.
            string? scopedKey = null;
            if (trimmedKey is not null)
            {
                scopedKey = $"remind:{serviceSessionId}:{assignment.Id}:{trimmedKey}";
                var existing = await notificationRepository.GetByIdempotencyKeyAsync(scopedKey, ct);
                if (existing is not null)
                    return Result<StaffNotificationResponse>.Success(ToResponse(existing, assignment.StaffId, session.Id));
            }

            // 8. Dùng lại nghiệp vụ tạo thông báo nội bộ để ghi một thông báo nhắc mới (chưa đọc).
            var created = await CreateAssignmentNotificationAsync(
                session.Id,
                assignment.Id,
                session.Room.RoomName,
                session.ExpectedStartAt,
                StaffNotificationType.REMINDER,
                scopedKey,
                ct);

            return Result<StaffNotificationResponse>.Created(ToResponse(created, assignment.StaffId, session.Id));
        }

        // OPS-07C & OPS-11: Lấy một trang thông báo mới nhất và tổng số chưa đọc của nhân viên đang đăng nhập.
        public async Task<Result<MyNotificationListResponse>> GetMyNotificationsAsync(
            long? cursor,
            int? pageSize,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // Suy ra staff_id từ JWT, chỉ cho phép tài khoản nhân viên hợp lệ.
            if (!currentUser.HasStaffRole() || currentUser.GetStaffId() is not { } staffId)
                return Result<MyNotificationListResponse>.Forbidden("Chỉ tài khoản nhân viên mới có quyền xem thông báo.");

            var errors = new Dictionary<string, string[]>();
            if (cursor is <= 0)
                errors["cursor"] = ["Cursor phải lớn hơn 0."];
            if (pageSize is < 1 or > MaxPageSize)
                errors["pageSize"] = [$"Kích thước trang phải từ 1 đến {MaxPageSize}."];
            if (errors.Count > 0)
                return Result<MyNotificationListResponse>.ValidationFailed(errors);

            // Đọc dư một dòng để biết còn trang sau; số chưa đọc tính trên mọi thông báo, không chỉ trang này.
            var size = pageSize ?? DefaultPageSize;
            var rows = await notificationRepository.GetPageByStaffIdAsync(staffId, cursor, size + 1, ct);
            var items = rows.Take(size).ToArray();
            var unreadCount = await notificationRepository.CountUnreadAsync(staffId, ct);

            return Result<MyNotificationListResponse>.Success(new MyNotificationListResponse(
                unreadCount, items, rows.Count > size ? items[^1].Id : null));
        }

        // OPS-07C: PATCH thông báo của nhân viên sở hữu; hiện chỉ hỗ trợ isRead = true (đánh dấu đã đọc).
        public async Task<Result<bool>> UpdateAsync(
            long notificationId,
            UpdateNotificationRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Kiểm tra quyền nhân viên và lấy staffId từ JWT.
            if (!currentUser.HasStaffRole() || currentUser.GetStaffId() is not { } staffId)
                return Result<bool>.Forbidden("Chỉ tài khoản nhân viên mới có quyền đánh dấu đã đọc thông báo.");

            if (notificationId <= 0)
                return Result<bool>.BadRequest("id", "Mã thông báo phải lớn hơn 0.");

            if (request?.IsRead is not true)
                return Result<bool>.BadRequest("isRead", "Chỉ hỗ trợ đánh dấu đã đọc: gửi isRead = true.");

            // 2. Tìm thông báo và xác minh quyền sở hữu của người nhận.
            var notification = await notificationRepository.GetByIdAsync(notificationId, ct);
            if (notification is null)
                return Result<bool>.NotFound("Không tìm thấy thông báo.");

            if (notification.StaffAssignment.StaffId != staffId)
                return Result<bool>.Forbidden("Bạn không có quyền thao tác trên thông báo của nhân viên khác.");

            // 3. Idempotent: nếu đã đọc trước đó thì giữ nguyên ReadAt và trả 204 ngay.
            if (notification.IsRead)
                return Result<bool>.NoContent();

            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await notificationRepository.SaveChangesAsync(ct);

            return Result<bool>.NoContent();
        }

        // Tạo tiêu đề và nội dung theo loại thông báo, mã phiên và tên phòng.
        internal static (string Title, string Message) BuildNotificationContent(
            long serviceSessionId,
            string roomName,
            DateTime? expectedStartAt,
            StaffNotificationType type)
        {
            // Nhân viên đọc trực tiếp nội dung này nên ghi giờ Việt Nam (D-12).
            var startTimeText = expectedStartAt.HasValue
                ? BusinessTime.ToLocal(expectedStartAt.Value).ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture)
                : "chưa xác định";

            return type switch
            {
                StaffNotificationType.ASSIGNED => (
                    "Phân công phiên dịch vụ mới",
                    $"Bạn được phân công phiên dịch vụ #{serviceSessionId} tại phòng {roomName} (dự kiến: {startTimeText})."),
                StaffNotificationType.REASSIGNED => (
                    "Điều chỉnh phân công phiên dịch vụ",
                    $"Bạn vừa được giao thay thế cho phiên dịch vụ #{serviceSessionId} tại phòng {roomName} (dự kiến: {startTimeText})."),
                StaffNotificationType.REMINDER => (
                    "Nhắc việc phiên dịch vụ",
                    $"Nhắc việc: Bạn có phiên dịch vụ #{serviceSessionId} tại phòng {roomName} (dự kiến: {startTimeText})."),
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };
        }

        // Ánh xạ thông báo và thông tin phân công liên quan sang phản hồi.
        private static StaffNotificationResponse ToResponse(StaffNotification notification, long staffId, long serviceSessionId) =>
            new(
                notification.Id,
                staffId,
                serviceSessionId,
                notification.StaffAssignmentId,
                notification.Type,
                notification.Title,
                notification.Message,
                notification.IsRead,
                notification.ReadAt,
                notification.CreatedAt);
    }
}
