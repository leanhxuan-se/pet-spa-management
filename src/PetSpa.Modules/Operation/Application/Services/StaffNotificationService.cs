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
        private const int DefaultPageSize = 50;
        private const int MaxPageSize = 100;

        // Nghiệp vụ nội bộ tạo đúng 1 thông báo chưa đọc; tham gia cùng transaction hiện tại nếu có.
        public async Task<StaffNotification> CreateAssignmentNotificationAsync(
            long serviceSessionId,
            long staffAssignmentId,
            string roomName,
            DateTime? expectedStartAt,
            StaffNotificationType type,
            CancellationToken ct)
        {
            // 1. Tạo tiêu đề và nội dung nhắc tới phiên và phòng.
            var (title, message) = BuildNotificationContent(serviceSessionId, roomName, expectedStartAt, type);

            // 2. Dựng thông báo chưa đọc (ReadAt = null) gắn với phân công.
            var notification = new StaffNotification
            {
                StaffAssignmentId = staffAssignmentId,
                Type = type,
                Title = title,
                Message = message,
                ReadAt = null,
                CreatedAt = DateTime.UtcNow
            };

            // 3. Lưu; nếu bên gọi đang mở giao dịch thì bản ghi nằm trong giao dịch đó.
            await notificationRepository.AddAsync(notification, ct);
            await notificationRepository.SaveChangesAsync(ct);

            return notification;
        }

        // OPS-07C: Gửi nhắc việc thủ công cho một phân công còn hiệu lực trên phiên WAITING.
        public async Task<Result<StaffNotificationResponse>> SendReminderAsync(
            long serviceSessionId,
            RemindAssignmentRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Chỉ quầy (lễ tân, quản lý) được nhắc việc; nhân viên chỉ nhận thông báo.
            if (!currentUser.CanManageOperations())
                return Result<StaffNotificationResponse>.Forbidden("Chỉ lễ tân và quản lý mới có quyền gửi nhắc việc.");

            // 2. Validate tham số đầu vào.
            if (serviceSessionId <= 0)
                return Result<StaffNotificationResponse>.BadRequest("id", "Mã phiên dịch vụ phải lớn hơn 0.");

            if (request is null || request.AssignmentId <= 0)
                return Result<StaffNotificationResponse>.BadRequest("assignmentId", "Mã phân công phải lớn hơn 0.");

            // 3. Đọc thông tin phiên dịch vụ kèm các phân công để xác định người nhận.
            var session = await notificationRepository.GetSessionWithAssignmentsAsync(serviceSessionId, ct);
            if (session is null)
                return Result<StaffNotificationResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            // 4. Kiểm tra trạng thái phiên: chỉ cho phép nhắc việc khi phiên còn ở trạng thái WAITING.
            if (session.Status != ServiceSessionStatus.WAITING)
                return Result<StaffNotificationResponse>.Conflict($"Chỉ có thể gửi nhắc việc khi phiên đang ở trạng thái WAITING (trạng thái hiện tại: {session.Status}).");

            // 5. Tìm đúng phân công thuộc phiên và kiểm tra còn hiệu lực (server tự xác định người nhận từ assignment.StaffId).
            var assignment = session.StaffAssignments.FirstOrDefault(sa => sa.Id == request.AssignmentId);
            if (assignment is null)
                return Result<StaffNotificationResponse>.NotFound("Không tìm thấy phân công thuộc phiên dịch vụ này.");

            if (assignment.RevokedAt != null)
                return Result<StaffNotificationResponse>.Conflict("Phân công đã bị thu hồi hoặc thay thế, không thể gửi nhắc việc.");

            // 6. Dùng lại nghiệp vụ tạo thông báo nội bộ để ghi một thông báo nhắc mới (chưa đọc).
            var created = await CreateAssignmentNotificationAsync(
                session.Id,
                assignment.Id,
                session.Room.RoomName,
                session.ExpectedStartAt,
                StaffNotificationType.REMINDER,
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
            // 1. Lấy staff_id từ JWT; chỉ tài khoản nhân viên hợp lệ mới xem được.
            var staffId = currentUser.GetStaffId();
            if (!currentUser.HasStaffRole() || staffId is null)
                return Result<MyNotificationListResponse>.Forbidden("Chỉ tài khoản nhân viên mới có quyền xem thông báo.");

            // 2. Kiểm tra tham số phân trang.
            var errors = new Dictionary<string, string[]>();
            if (cursor.HasValue && cursor.Value <= 0)
                errors["cursor"] = ["Cursor phải lớn hơn 0."];
            if (pageSize.HasValue && (pageSize.Value < 1 || pageSize.Value > MaxPageSize))
                errors["pageSize"] = [$"Kích thước trang phải từ 1 đến {MaxPageSize}."];
            if (errors.Count > 0)
                return Result<MyNotificationListResponse>.ValidationFailed(errors);

            // 3. Đọc dư một dòng (size + 1) để biết còn trang sau hay không.
            var size = pageSize ?? DefaultPageSize;
            var rows = await notificationRepository.GetPageByStaffIdAsync(staffId.Value, cursor, size + 1, ct);
            var items = rows.Take(size).ToArray();

            long? nextCursor = null;
            if (rows.Count > size)
                nextCursor = items[^1].Id;

            // 4. Số chưa đọc tính trên mọi thông báo của nhân viên, không chỉ trang này.
            var unreadCount = await notificationRepository.CountUnreadAsync(staffId.Value, ct);

            return Result<MyNotificationListResponse>.Success(new MyNotificationListResponse(unreadCount, items, nextCursor));
        }

        // OPS-07C: PATCH thông báo của nhân viên sở hữu; hiện chỉ hỗ trợ isRead = true (đánh dấu đã đọc).
        public async Task<Result<bool>> UpdateAsync(
            long notificationId,
            UpdateNotificationRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Kiểm tra quyền nhân viên và lấy staffId từ JWT.
            var staffId = currentUser.GetStaffId();
            if (!currentUser.HasStaffRole() || staffId is null)
                return Result<bool>.Forbidden("Chỉ tài khoản nhân viên mới có quyền đánh dấu đã đọc thông báo.");

            if (notificationId <= 0)
                return Result<bool>.BadRequest("id", "Mã thông báo phải lớn hơn 0.");

            if (request is null || request.IsRead != true)
                return Result<bool>.BadRequest("isRead", "Chỉ hỗ trợ đánh dấu đã đọc: gửi isRead = true.");

            // 2. Tìm thông báo và xác minh quyền sở hữu của người nhận.
            var notification = await notificationRepository.GetByIdAsync(notificationId, ct);
            if (notification is null)
                return Result<bool>.NotFound("Không tìm thấy thông báo.");

            if (notification.StaffAssignment.StaffId != staffId)
                return Result<bool>.Forbidden("Bạn không có quyền thao tác trên thông báo của nhân viên khác.");

            // 3. Gọi lại an toàn (idempotent): nếu đã đọc trước đó thì giữ nguyên ReadAt và trả 204 ngay.
            if (notification.ReadAt != null)
                return Result<bool>.NoContent();

            // 4. Ghi thời điểm đọc và lưu.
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
                notification.ReadAt,
                notification.CreatedAt);
    }
}
