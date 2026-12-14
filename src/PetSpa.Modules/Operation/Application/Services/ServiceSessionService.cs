// Xử lý tra cứu, lên lịch và đồng bộ trạng thái phiên dịch vụ.
using System.Security.Claims;
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Booking.Domain.Enums;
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
    // Xử lý xem chi tiết phiên, điều chỉnh phòng/giờ dự kiến, bắt đầu thực hiện phiên và danh sách việc cá nhân.
    internal class ServiceSessionService(IServiceSessionRepository serviceSessionRepository, IBookingModule booking)
    {
        // OPS-07C: Xem chi tiết phiên dịch vụ (kiểm tra lại quyền phân công còn hiệu lực đối với nhân viên).
        public async Task<Result<ServiceSessionResponse>> GetByIdAsync(
            long id,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Chỉ tài khoản nhân viên hợp lệ mới được truy cập phiên dịch vụ.
            if (!currentUser.HasStaffRole())
                return Result<ServiceSessionResponse>.Forbidden("Bạn không có quyền xem chi tiết phiên dịch vụ.");

            if (id <= 0)
                return Result<ServiceSessionResponse>.BadRequest("id", "Mã phiên dịch vụ phải lớn hơn 0.");

            // 2. Đọc chi tiết phiên dịch vụ.
            var session = await serviceSessionRepository.GetByIdReadOnlyAsync(id, ct);
            if (session is null)
                return Result<ServiceSessionResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            // 3. Nếu không phải Lễ tân/Quản lý/Admin thì phải có phân công còn hiệu lực (chưa bị thu hồi) trên phiên này.
            if (!currentUser.CanManageOperations())
            {
                var staffId = currentUser.GetStaffId();
                var hasActiveAssignment = staffId.HasValue
                    && session.StaffAssignments.Any(sa => sa.RevokedAt == null && sa.StaffId == staffId.Value);

                if (!hasActiveAssignment)
                    return Result<ServiceSessionResponse>.Forbidden("Đã thu hồi phân công hoặc bạn không có quyền truy cập phiên dịch vụ này.");
            }

            // 4. Kèm thông tin chăm sóc (thú cưng, dịch vụ, ghi chú) cho người đã qua kiểm tra quyền ở trên.
            var care = await LoadCareAsync([session.BookingDetailId], ct);
            var activeStaffIds = GetActiveStaffIds(session);
            return Result<ServiceSessionResponse>.Success(
                ToResponse(session, session.Room?.RoomName ?? string.Empty, activeStaffIds) with
                {
                    Care = care.GetValueOrDefault(session.BookingDetailId)
                });
        }

        // Đọc thông tin chăm sóc theo mã dòng dịch vụ; dòng không đọc được thì bỏ qua thay vì làm hỏng phiên.
        private async Task<Dictionary<long, SessionCareResponse>> LoadCareAsync(
            IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct)
        {
            var contexts = await booking.GetDetailCareContextsAsync(bookingDetailIds, ct);
            return contexts.ToDictionary(
                c => c.BookingDetailId,
                c => new SessionCareResponse(c.PetName, c.Species, c.WeightKg, c.ServiceName, c.SpecialNote));
        }

        // PATCH phiên: điều phối phòng/giờ (OPS-06A) hoặc chuyển trạng thái bắt đầu/hoàn tất (OPS-08).
        // Hai nhóm thao tác do hai vai trò khác nhau thực hiện nên không gửi chung trong một yêu cầu.
        public Task<Result<ServiceSessionResponse>> PatchAsync(
            long id,
            UpdateServiceSessionRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            if (request is null || (!request.HasPlan && request.Status is null))
                return Task.FromResult(Result<ServiceSessionResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa."));

            if (request.Status is not { } status)
                return UpdateAsync(id, request, currentUser, ct);

            if (request.HasPlan)
                return Task.FromResult(Result<ServiceSessionResponse>.BadRequest(
                    "status", "Không gửi status cùng phòng hoặc giờ dự kiến; điều phối và chuyển trạng thái là hai yêu cầu riêng."));

            return status switch
            {
                ServiceSessionStatus.IN_PROGRESS or ServiceSessionStatus.COMPLETED => ChangeStatusAsync(id, currentUser, status, ct),
                _ => Task.FromResult(Result<ServiceSessionResponse>.BadRequest(
                    "status", "Trạng thái phải là IN_PROGRESS (bắt đầu) hoặc COMPLETED (hoàn tất); sự cố dùng POST /incident."))
            };
        }

        // OPS-06A: Điều chỉnh phòng và khung giờ dự kiến cho phiên WAITING; trường không gửi giữ nguyên.
        private async Task<Result<ServiceSessionResponse>> UpdateAsync(
            long id,
            UpdateServiceSessionRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Kiểm tra quyền điều phối (Lễ tân, Quản lý, Admin).
            if (!currentUser.CanManageOperations())
                return Result<ServiceSessionResponse>.Forbidden("Chỉ lễ tân và quản lý mới có quyền điều chỉnh phiên dịch vụ.");

            if (id <= 0)
                return Result<ServiceSessionResponse>.BadRequest("id", "Mã phiên dịch vụ phải lớn hơn 0.");

            if (request is null)
                return Result<ServiceSessionResponse>.BadRequest("message", "Dữ liệu cập nhật phiên dịch vụ không được để trống.");

            await using var transaction = await serviceSessionRepository.BeginWriteAsync(ct);
            var session = await serviceSessionRepository.GetByIdWithDetailsAsync(id, ct);
            if (session is null)
                return Result<ServiceSessionResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            // Ghép giá trị mới với kế hoạch đang lưu.
            var roomId = request.RoomId ?? session.RoomId;
            var expectedStart = request.ExpectedStartAt ?? session.ExpectedStartAt;
            var expectedFinish = request.ExpectedFinishAt ?? session.ExpectedFinishAt;

            var errors = new Dictionary<string, string[]>();
            if (roomId <= 0)
                errors["roomId"] = ["Mã phòng phải lớn hơn 0."];
            if (expectedStart is null)
                errors["expectedStartAt"] = ["Cần thời gian bắt đầu dự kiến."];
            if (expectedFinish is null)
                errors["expectedFinishAt"] = ["Cần thời gian kết thúc dự kiến."];
            if (errors.Count > 0)
                return Result<ServiceSessionResponse>.ValidationFailed(errors);

            var startUtc = NormalizeUtc(expectedStart!.Value);
            var endUtc = NormalizeUtc(expectedFinish!.Value);
            if (startUtc >= endUtc)
                errors["time"] = ["Thời gian bắt đầu dự kiến phải nhỏ hơn thời gian kết thúc dự kiến."];

            if (errors.Count > 0)
                return Result<ServiceSessionResponse>.ValidationFailed(errors);

            // 3. Chỉ cho phép điều chỉnh phiên đang ở trạng thái WAITING.
            if (session.Status != ServiceSessionStatus.WAITING)
                return Result<ServiceSessionResponse>.Conflict($"Chỉ có thể điều chỉnh phiên đang ở trạng thái WAITING (trạng thái hiện tại: {session.Status}).");

            // 4. Kiểm tra phòng đích tồn tại, khả dụng và không bị trùng phiên khác.
            var room = await serviceSessionRepository.GetRoomByIdAsync(roomId, ct);
            if (room is null)
                return Result<ServiceSessionResponse>.Conflict("Phòng đích không tồn tại.");

            if (room.Status != RoomStatus.AVAILABLE)
                return Result<ServiceSessionResponse>.Conflict($"Phòng '{room.RoomName}' hiện không khả dụng ({room.Status}).");

            var hasRoomConflict = await serviceSessionRepository.HasOverlappingRoomSessionAsync(
                roomId,
                startUtc,
                endUtc,
                session.Id,
                ct);
            if (hasRoomConflict)
                return Result<ServiceSessionResponse>.Conflict($"Phòng '{room.RoomName}' đã có phiên dịch vụ khác trùng khung giờ.");

            // 5. Kiểm tra lại trạng thái, ca làm và lịch trùng của từng nhân viên đang có phân công còn hiệu lực.
            var assignedStaff = session.StaffAssignments
                .Where(sa => sa.RevokedAt == null)
                .Select(sa => sa.Staff)
                .DistinctBy(st => st.Id)
                .OrderBy(st => st.Id)
                .ToList();
            var assignedStaffIds = assignedStaff.Select(st => st.Id).ToArray();

            if (assignedStaff.Count > 0)
            {
                var inactiveStaff = assignedStaff.Where(st => st.Status != StaffStatus.ACTIVE).ToList();
                if (inactiveStaff.Count > 0)
                {
                    return Result<ServiceSessionResponse>.Conflict(
                        $"Nhân viên đã phân công không còn hoạt động: {string.Join(", ", inactiveStaff.Select(st => st.FullName))}.");
                }

                var startDate = BusinessTime.DateOf(startUtc);
                var endDate = BusinessTime.DateOf(endUtc);
                if (startDate != endDate)
                {
                    return Result<ServiceSessionResponse>.Conflict(
                        "Khung giờ phiên mới vượt qua ranh giới ngày nên không đảm bảo ca làm việc cho nhân viên đã phân công.");
                }

                var coveringStaffIds = await serviceSessionRepository.GetStaffIdsWithCoveringShiftAsync(
                    assignedStaffIds,
                    startDate,
                    BusinessTime.TimeOf(startUtc),
                    BusinessTime.TimeOf(endUtc),
                    ct);
                var missingShiftStaff = assignedStaff.Where(st => !coveringStaffIds.Contains(st.Id)).ToList();
                if (missingShiftStaff.Count > 0)
                {
                    return Result<ServiceSessionResponse>.Conflict(
                        $"Nhân viên đã phân công không có ca làm việc bao phủ khung giờ mới: {string.Join(", ", missingShiftStaff.Select(st => st.FullName))}.");
                }

                var busyStaffIds = await serviceSessionRepository.GetStaffIdsWithOverlappingAssignmentAsync(
                    assignedStaffIds,
                    startUtc,
                    endUtc,
                    session.Id,
                    ct);
                if (busyStaffIds.Count > 0)
                {
                    var busyStaffNames = assignedStaff
                        .Where(st => busyStaffIds.Contains(st.Id))
                        .Select(st => st.FullName);
                    return Result<ServiceSessionResponse>.Conflict(
                        $"Nhân viên đã phân công bị trùng lịch với phiên khác trong khung giờ mới: {string.Join(", ", busyStaffNames)}.");
                }
            }

            // 6. Cập nhật trực tiếp phòng và khung giờ dự kiến mới trên chính phiên hiện tại.
            session.RoomId = roomId;
            session.ExpectedStartAt = startUtc;
            session.ExpectedFinishAt = endUtc;
            session.UpdatedAt = DateTime.UtcNow;

            await serviceSessionRepository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<ServiceSessionResponse>.Success(ToResponse(session, room.RoomName, assignedStaffIds));
        }

        // D-24: báo sự cố khiến dịch vụ không thể thực hiện. Lịch đã check-in không được hủy dịch vụ,
        // nên phiên WAITING hoặc IN_PROGRESS chỉ dừng qua nghiệp vụ này, kèm lý do và người báo.
        // Quầy (lễ tân, quản lý) hoặc nhân viên đang được giao phiên được báo; báo lại phiên đã dừng trả kết quả cũ.
        public async Task<Result<ServiceSessionResponse>> ReportIncidentAsync(
            long id, ReportIncidentRequest? request, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            var staffId = currentUser.GetStaffId();
            var isFrontDesk = currentUser.CanManageOperations();
            if (!isFrontDesk && (!currentUser.HasStaffRole() || staffId is null))
                return Result<ServiceSessionResponse>.Forbidden("Bạn không có quyền báo sự cố cho phiên dịch vụ.");

            if (id <= 0)
                return Result<ServiceSessionResponse>.BadRequest("id", "Mã phiên dịch vụ phải lớn hơn 0.");

            var reason = request?.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length > 500)
                return Result<ServiceSessionResponse>.BadRequest("reason", "Lý do sự cố phải có từ 1 đến 500 ký tự.");

            await using var transaction = await serviceSessionRepository.BeginWriteAsync(ct);
            var session = await serviceSessionRepository.GetByIdWithDetailsAsync(id, ct);
            if (session is null)
                return Result<ServiceSessionResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            if (!isFrontDesk && !session.StaffAssignments.Any(sa => sa.RevokedAt == null && sa.StaffId == staffId))
                return Result<ServiceSessionResponse>.Forbidden("Bạn không được phân công thực hiện phiên này.");

            if (session.Status == ServiceSessionStatus.INTERRUPTED)
                return Result<ServiceSessionResponse>.Success(ToResponse(session));
            if (session.Status is not (ServiceSessionStatus.WAITING or ServiceSessionStatus.IN_PROGRESS))
                return Result<ServiceSessionResponse>.Conflict(
                    $"Chỉ báo sự cố cho phiên WAITING hoặc IN_PROGRESS (trạng thái hiện tại: {session.Status}).");

            // Dừng phiên và giữ phân công làm lịch sử; phiên INTERRUPTED không còn chiếm phòng hay nhân viên.
            var utcNow = DateTime.UtcNow;
            var now = utcNow.AddTicks(-(utcNow.Ticks % 10));
            session.Status = ServiceSessionStatus.INTERRUPTED;
            session.IncidentReason = reason;
            session.InterruptedAt = now;
            session.InterruptedByAccountId = currentUser.GetAccountId();
            session.UpdatedAt = now;
            await serviceSessionRepository.SaveChangesAsync(ct);

            // Dòng dịch vụ chuyển INTERRUPTED để không tính tiền; Booking từ chối thì cả giao dịch quay lui.
            var sync = await booking.SyncDetailStatusAsync(session.BookingDetailId,
                BookingDetailStatus.INTERRUPTED, transaction.GetDbTransaction(), ct);
            if (sync.Status != BookingContractStatus.Success)
                return Result<ServiceSessionResponse>.Conflict(sync.Message ?? "Không thể đồng bộ dòng dịch vụ.");

            await transaction.CommitAsync(ct);
            return Result<ServiceSessionResponse>.Success(ToResponse(session));
        }

        // Đổi trạng thái phiên (bắt đầu, hoàn tất) và đồng bộ chi tiết lịch hẹn trong cùng giao dịch.
        private async Task<Result<ServiceSessionResponse>> ChangeStatusAsync(long id, ClaimsPrincipal currentUser,
            ServiceSessionStatus target, CancellationToken ct)
        {
            // Chỉ nhân viên được giao mới bắt đầu hoặc hoàn tất phiên.
            var staffId = currentUser.GetStaffId();
            if (!currentUser.HasStaffRole() || staffId is null)
                return Result<ServiceSessionResponse>.Forbidden("Bạn không có quyền thực hiện thao tác này.");

            if (id <= 0)
                return Result<ServiceSessionResponse>.BadRequest("id", "Mã phiên dịch vụ phải lớn hơn 0.");

            // Đọc phiên trong giao dịch rồi kiểm tra phân công và trạng thái hiện tại.
            await using var transaction = await serviceSessionRepository.BeginWriteAsync(ct);
            var session = await serviceSessionRepository.GetByIdWithDetailsAsync(id, ct);
            if (session is null)
                return Result<ServiceSessionResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            if (!session.StaffAssignments.Any(sa => sa.RevokedAt == null && sa.StaffId == staffId))
                return Result<ServiceSessionResponse>.Forbidden("Bạn không được phân công thực hiện phiên này.");

            var requiredStatus = target == ServiceSessionStatus.COMPLETED
                ? ServiceSessionStatus.IN_PROGRESS : ServiceSessionStatus.WAITING;
            if (session.Status != target && session.Status != requiredStatus)
                return Result<ServiceSessionResponse>.Conflict($"Phiên ở trạng thái {session.Status}, cần {requiredStatus}.");

            // Cập nhật trạng thái và các mốc thời gian thực tế khi cần.
            if (session.Status != target)
            {
                if (target == ServiceSessionStatus.IN_PROGRESS &&
                    (session.Room?.Status != RoomStatus.AVAILABLE
                        || await serviceSessionRepository.HasRunningRoomSessionAsync(session.RoomId, ct)))
                    return Result<ServiceSessionResponse>.Conflict("Phòng chưa khả dụng để bắt đầu phiên.");

                var utcNow = DateTime.UtcNow;
                var now = utcNow.AddTicks(-(utcNow.Ticks % 10));
                session.Status = target;
                session.UpdatedAt = now;
                if (target == ServiceSessionStatus.IN_PROGRESS)
                    session.StartedAt ??= now;
                else
                    session.FinishedAt ??= now;

                await serviceSessionRepository.SaveChangesAsync(ct);
            }

            // Đồng bộ trạng thái cho chi tiết lịch hẹn rồi xác nhận giao dịch.
            var detailStatus = target == ServiceSessionStatus.IN_PROGRESS
                ? BookingDetailStatus.WORKING : BookingDetailStatus.COMPLETED;
            var sync = await booking.SyncDetailStatusAsync(session.BookingDetailId,
                detailStatus, transaction.GetDbTransaction(), ct);
            if (sync.Status != BookingContractStatus.Success)
                return Result<ServiceSessionResponse>.Conflict(sync.Message ?? "Không thể đồng bộ dòng dịch vụ.");

            await transaction.CommitAsync(ct);
            return Result<ServiceSessionResponse>.Success(ToResponse(session));
        }

        // OPS-11: Lấy danh sách các phiên dịch vụ có phân công còn hiệu lực của nhân viên đang đăng nhập.
        // Phiên chưa xong luôn có mặt; phiên đã hoàn tất hoặc dừng vì sự cố chỉ lấy trong khoảng ngày.
        public async Task<Result<IReadOnlyList<MyServiceSessionResponse>>> GetMyAssignedSessionsAsync(
            DateOnly? from,
            DateOnly? to,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            if (!currentUser.HasStaffRole() || currentUser.GetStaffId() is not { } staffId)
                return Result<IReadOnlyList<MyServiceSessionResponse>>.Forbidden("Chỉ tài khoản nhân viên mới có quyền xem danh sách công việc được giao.");

            if (!PersonalDateWindow.TryRead(from, to, BusinessTime.Today, out var window, out var errors))
                return Result<IReadOnlyList<MyServiceSessionResponse>>.ValidationFailed(errors);

            var sessions = await serviceSessionRepository.GetActiveAssignedSessionsByStaffIdAsync(staffId, window, ct);
            if (sessions.Count == 0)
                return Result<IReadOnlyList<MyServiceSessionResponse>>.Success(sessions);

            // Chỉ phiên của chính nhân viên (đã lọc theo phân công hiệu lực) mới được kèm thông tin chăm sóc.
            var care = await LoadCareAsync(sessions.Select(s => s.BookingDetailId).Distinct().ToArray(), ct);
            IReadOnlyList<MyServiceSessionResponse> enriched = sessions
                .Select(s => s with { Care = care.GetValueOrDefault(s.BookingDetailId) }).ToArray();
            return Result<IReadOnlyList<MyServiceSessionResponse>>.Success(enriched);
        }

        // Lấy và sắp xếp mã nhân viên của các phân công còn hiệu lực.
        private static long[] GetActiveStaffIds(ServiceSession session) =>
            session.StaffAssignments
                .Where(sa => sa.RevokedAt == null)
                .Select(sa => sa.StaffId)
                .Distinct()
                .OrderBy(id => id)
                .ToArray();

        // Chuyển dữ liệu phiên dịch vụ sang cấu trúc phản hồi HTTP.
        internal static ServiceSessionResponse ToResponse(ServiceSession session)
            => ToResponse(session, session.Room?.RoomName ?? string.Empty, GetActiveStaffIds(session));

        // Chuyển dữ liệu phiên dịch vụ sang cấu trúc phản hồi HTTP.
        internal static ServiceSessionResponse ToResponse(
            ServiceSession session,
            string roomName,
            IReadOnlyList<long> assignedStaffIds) =>
            new(
                session.Id,
                session.BookingDetailId,
                session.RoomId,
                roomName,
                session.Status,
                session.ExpectedStartAt,
                session.ExpectedFinishAt,
                session.StartedAt,
                session.FinishedAt,
                session.CreatedAt,
                session.UpdatedAt,
                assignedStaffIds,
                session.Status == ServiceSessionStatus.INTERRUPTED
                    ? new SessionIncidentResponse(session.IncidentReason!, session.InterruptedAt!.Value, session.InterruptedByAccountId)
                    : null);

        // Đưa thời điểm về UTC để so sánh và lưu thống nhất.
        private static DateTime NormalizeUtc(DateTime value) => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
