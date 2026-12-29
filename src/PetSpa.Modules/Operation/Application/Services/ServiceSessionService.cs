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
            if (!currentUser.CanManageOperations() && !IsAssignedTo(session, currentUser.GetStaffId()))
                return Result<ServiceSessionResponse>.Forbidden("Đã thu hồi phân công hoặc bạn không có quyền truy cập phiên dịch vụ này.");

            // 4. Kèm thông tin chăm sóc (thú cưng, dịch vụ, ghi chú) cho người đã qua kiểm tra quyền ở trên.
            var care = await LoadCareAsync([session.BookingDetailId], ct);
            var response = ToResponse(session, session.Room?.RoomName ?? string.Empty, GetActiveStaffIds(session));
            return Result<ServiceSessionResponse>.Success(response with
            {
                Care = care.GetValueOrDefault(session.BookingDetailId)
            });
        }

        // Đọc thông tin chăm sóc theo mã dòng dịch vụ; dòng không đọc được thì bỏ qua thay vì làm hỏng phiên.
        private async Task<Dictionary<long, SessionCareResponse>> LoadCareAsync(
            IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct)
        {
            var contexts = await booking.GetDetailCareContextsAsync(bookingDetailIds, ct);

            var result = new Dictionary<long, SessionCareResponse>();
            foreach (var c in contexts)
                result.Add(c.BookingDetailId, new SessionCareResponse(c.PetName, c.Species, c.WeightKg, c.ServiceName, c.SpecialNote));
            return result;
        }

        // PATCH phiên: điều phối phòng/giờ (OPS-06A) hoặc chuyển trạng thái bắt đầu/hoàn tất (OPS-08).
        // Hai nhóm thao tác do hai vai trò khác nhau thực hiện nên không gửi chung trong một yêu cầu.
        public Task<Result<ServiceSessionResponse>> PatchAsync(
            long id,
            UpdateServiceSessionRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Body phải có ít nhất một trường.
            if (request is null || (!request.HasPlan && request.Status is null))
                return Task.FromResult(Result<ServiceSessionResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa."));

            // 2. Không có status: đây là yêu cầu điều phối phòng/giờ.
            if (request.Status is null)
                return UpdateAsync(id, request, currentUser, ct);

            // 3. Có status: không được gửi kèm phòng/giờ.
            if (request.HasPlan)
                return Task.FromResult(Result<ServiceSessionResponse>.BadRequest(
                    "status", "Không gửi status cùng phòng hoặc giờ dự kiến; điều phối và chuyển trạng thái là hai yêu cầu riêng."));

            // 4. Chỉ nhận bắt đầu hoặc hoàn tất; sự cố có API riêng.
            var status = request.Status.Value;
            if (status == ServiceSessionStatus.IN_PROGRESS || status == ServiceSessionStatus.COMPLETED)
                return ChangeStatusAsync(id, currentUser, status, ct);

            return Task.FromResult(Result<ServiceSessionResponse>.BadRequest(
                "status", "Trạng thái phải là IN_PROGRESS (bắt đầu) hoặc COMPLETED (hoàn tất); sự cố dùng POST /incident."));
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

            // 2. Mở giao dịch, khóa và đọc phiên kèm phòng, phân công.
            await using var transaction = await serviceSessionRepository.BeginWriteAsync(ct);
            var session = await serviceSessionRepository.GetForUpdateAsync(id, ct);
            if (session is null)
                return Result<ServiceSessionResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            // 3. Ghép giá trị mới với kế hoạch đang lưu rồi kiểm tra.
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

            var startUtc = UtcTime.Normalize(expectedStart!.Value);
            var endUtc = UtcTime.Normalize(expectedFinish!.Value);
            if (startUtc >= endUtc)
            {
                errors["time"] = ["Thời gian bắt đầu dự kiến phải nhỏ hơn thời gian kết thúc dự kiến."];
                return Result<ServiceSessionResponse>.ValidationFailed(errors);
            }

            // 4. Chỉ cho phép điều chỉnh phiên đang ở trạng thái WAITING.
            if (session.Status != ServiceSessionStatus.WAITING)
                return Result<ServiceSessionResponse>.Conflict($"Chỉ có thể điều chỉnh phiên đang ở trạng thái WAITING (trạng thái hiện tại: {session.Status}).");

            // 5. Khóa phòng đích rồi kiểm tra tồn tại, khả dụng và không bị trùng phiên khác.
            var room = await serviceSessionRepository.GetRoomForUpdateAsync(roomId, ct);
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

            // 6. Nhân viên đang được giao vẫn phải làm được phiên ở khung giờ mới; khóa họ trước khi kiểm tra.
            var assignedStaff = session.StaffAssignments
                .Where(sa => sa.RevokedAt == null)
                .Select(sa => sa.Staff)
                .DistinctBy(st => st.Id)
                .OrderBy(st => st.Id)
                .ToList();
            var assignedStaffIds = assignedStaff.Select(st => st.Id).ToArray();
            if (assignedStaff.Count > 0)
            {
                await serviceSessionRepository.LockStaffAsync(assignedStaffIds, ct);
                var staffError = await CheckAssignedStaffAsync(session.Id, assignedStaff, startUtc, endUtc, ct);
                if (staffError is not null)
                    return Result<ServiceSessionResponse>.Conflict(staffError);
            }

            // 7. Cập nhật phòng và khung giờ dự kiến mới trên chính phiên hiện tại rồi lưu.
            session.RoomId = roomId;
            session.ExpectedStartAt = startUtc;
            session.ExpectedFinishAt = endUtc;
            session.UpdatedAt = DateTime.UtcNow;

            await serviceSessionRepository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<ServiceSessionResponse>.Success(ToResponse(session, room.RoomName, assignedStaffIds));
        }

        // Kiểm tra từng nhân viên đang được giao: còn hoạt động, có ca bao phủ khung giờ mới và không trùng phiên khác.
        // Trả thông báo lỗi đầu tiên gặp phải, hoặc null nếu mọi người đều ổn.
        private async Task<string?> CheckAssignedStaffAsync(
            long sessionId, List<Staff> assignedStaff, DateTime startUtc, DateTime endUtc, CancellationToken ct)
        {
            // 1. Mọi nhân viên phải còn ACTIVE.
            var inactiveStaff = assignedStaff.Where(st => st.Status != StaffStatus.ACTIVE).ToList();
            if (inactiveStaff.Count > 0)
                return $"Nhân viên đã phân công không còn hoạt động: {JoinNames(inactiveStaff)}.";

            // 2. Ca làm tính theo ngày nghiệp vụ, nên khung giờ không được vắt qua hai ngày.
            var startDate = BusinessTime.DateOf(startUtc);
            var endDate = BusinessTime.DateOf(endUtc);
            if (startDate != endDate)
                return "Khung giờ phiên mới vượt qua ranh giới ngày nên không đảm bảo ca làm việc cho nhân viên đã phân công.";

            // 3. Mỗi người phải có ca làm bao phủ trọn khung giờ mới.
            var assignedStaffIds = assignedStaff.Select(st => st.Id).ToArray();
            var coveringStaffIds = await serviceSessionRepository.GetStaffIdsWithCoveringShiftAsync(
                assignedStaffIds,
                startDate,
                BusinessTime.TimeOf(startUtc),
                BusinessTime.TimeOf(endUtc),
                ct);
            var missingShiftStaff = assignedStaff.Where(st => !coveringStaffIds.Contains(st.Id)).ToList();
            if (missingShiftStaff.Count > 0)
                return $"Nhân viên đã phân công không có ca làm việc bao phủ khung giờ mới: {JoinNames(missingShiftStaff)}.";

            // 4. Không ai bị trùng với phiên khác (bỏ qua chính phiên đang sửa).
            var busyStaffIds = await serviceSessionRepository.GetStaffIdsWithOverlappingAssignmentAsync(
                assignedStaffIds,
                startUtc,
                endUtc,
                sessionId,
                ct);
            if (busyStaffIds.Count > 0)
            {
                var busyStaff = assignedStaff.Where(st => busyStaffIds.Contains(st.Id)).ToList();
                return $"Nhân viên đã phân công bị trùng lịch với phiên khác trong khung giờ mới: {JoinNames(busyStaff)}.";
            }

            return null;
        }

        // D-24: báo sự cố khiến dịch vụ không thể thực hiện. Lịch đã check-in không được hủy dịch vụ,
        // nên phiên WAITING hoặc IN_PROGRESS chỉ dừng qua nghiệp vụ này, kèm lý do và người báo.
        // Quầy (lễ tân, quản lý) hoặc nhân viên đang được giao phiên được báo; báo lại phiên đã dừng trả kết quả cũ.
        public async Task<Result<ServiceSessionResponse>> ReportIncidentAsync(
            long id, ReportIncidentRequest? request, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // 1. Người báo phải là quầy, hoặc là nhân viên có mã nhân viên.
            var staffId = currentUser.GetStaffId();
            var isFrontDesk = currentUser.CanManageOperations();
            var isStaff = currentUser.HasStaffRole() && staffId is not null;
            if (!isFrontDesk && !isStaff)
                return Result<ServiceSessionResponse>.Forbidden("Bạn không có quyền báo sự cố cho phiên dịch vụ.");

            // 2. Kiểm tra mã phiên và lý do.
            if (id <= 0)
                return Result<ServiceSessionResponse>.BadRequest("id", "Mã phiên dịch vụ phải lớn hơn 0.");

            var reason = request?.Reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length > 500)
                return Result<ServiceSessionResponse>.BadRequest("reason", "Lý do sự cố phải có từ 1 đến 500 ký tự.");

            // 3. Mở giao dịch, khóa và đọc phiên.
            await using var transaction = await serviceSessionRepository.BeginWriteAsync(ct);
            var session = await serviceSessionRepository.GetForUpdateAsync(id, ct);
            if (session is null)
                return Result<ServiceSessionResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            // 4. Nhân viên chỉ được báo sự cố cho phiên mình đang được giao.
            if (!isFrontDesk && !IsAssignedTo(session, staffId))
                return Result<ServiceSessionResponse>.Forbidden("Bạn không được phân công thực hiện phiên này.");

            // 5. Đã báo rồi thì trả kết quả cũ; chỉ phiên chưa xong mới báo được.
            if (session.Status == ServiceSessionStatus.INTERRUPTED)
                return Result<ServiceSessionResponse>.Success(ToResponse(session));
            if (session.Status != ServiceSessionStatus.WAITING && session.Status != ServiceSessionStatus.IN_PROGRESS)
                return Result<ServiceSessionResponse>.Conflict(
                    $"Chỉ báo sự cố cho phiên WAITING hoặc IN_PROGRESS (trạng thái hiện tại: {session.Status}).");

            // 6. Dừng phiên và giữ phân công làm lịch sử; phiên INTERRUPTED không còn chiếm phòng hay nhân viên.
            var now = UtcTime.Now();
            session.Status = ServiceSessionStatus.INTERRUPTED;
            session.IncidentReason = reason;
            session.InterruptedAt = now;
            session.InterruptedByAccountId = currentUser.GetAccountId();
            session.UpdatedAt = now;
            await serviceSessionRepository.SaveChangesAsync(ct);

            // 7. Dòng dịch vụ ở Booking chuyển INTERRUPTED để không tính tiền; Booking từ chối thì cả giao dịch quay lui.
            var sync = await booking.SyncDetailStatusAsync(session.BookingDetailId,
                BookingDetailStatus.INTERRUPTED, transaction.GetDbTransaction(), ct);
            if (sync.Status != BookingContractStatus.Success)
                return Result<ServiceSessionResponse>.Conflict(sync.Message ?? "Không thể đồng bộ dòng dịch vụ.");

            // 8. Xác nhận giao dịch.
            await transaction.CommitAsync(ct);
            return Result<ServiceSessionResponse>.Success(ToResponse(session));
        }

        // Đổi trạng thái phiên (WAITING -> IN_PROGRESS, IN_PROGRESS -> COMPLETED)
        // và đồng bộ dòng dịch vụ ở Booking trong cùng giao dịch.
        private async Task<Result<ServiceSessionResponse>> ChangeStatusAsync(long id, ClaimsPrincipal currentUser,
            ServiceSessionStatus target, CancellationToken ct)
        {
            // 1. Chỉ nhân viên (có mã nhân viên) mới bắt đầu hoặc hoàn tất phiên.
            var staffId = currentUser.GetStaffId();
            if (!currentUser.HasStaffRole() || staffId is null)
                return Result<ServiceSessionResponse>.Forbidden("Bạn không có quyền thực hiện thao tác này.");

            if (id <= 0)
                return Result<ServiceSessionResponse>.BadRequest("id", "Mã phiên dịch vụ phải lớn hơn 0.");

            // 2. Mở giao dịch, khóa và đọc phiên, rồi kiểm tra người gọi đang được giao phiên này.
            await using var transaction = await serviceSessionRepository.BeginWriteAsync(ct);
            var session = await serviceSessionRepository.GetForUpdateAsync(id, ct);
            if (session is null)
                return Result<ServiceSessionResponse>.NotFound("Không tìm thấy phiên dịch vụ.");

            if (!IsAssignedTo(session, staffId))
                return Result<ServiceSessionResponse>.Forbidden("Bạn không được phân công thực hiện phiên này.");

            // 3. Phiên phải ở trạng thái liền trước (hoặc đã ở đúng trạng thái đích, khi gửi lại yêu cầu).
            var requiredStatus = target == ServiceSessionStatus.COMPLETED
                ? ServiceSessionStatus.IN_PROGRESS
                : ServiceSessionStatus.WAITING;
            if (session.Status != target && session.Status != requiredStatus)
                return Result<ServiceSessionResponse>.Conflict($"Phiên ở trạng thái {session.Status}, cần {requiredStatus}.");

            // 4. Chuyển trạng thái nếu chưa chuyển.
            if (session.Status != target)
            {
                // 4a. Bắt đầu phiên thì khóa phòng; phòng phải khả dụng và không có phiên khác đang chạy.
                if (target == ServiceSessionStatus.IN_PROGRESS)
                {
                    var room = await serviceSessionRepository.GetRoomForUpdateAsync(session.RoomId, ct);
                    var roomAvailable = room?.Status == RoomStatus.AVAILABLE;
                    if (!roomAvailable || await serviceSessionRepository.HasRunningRoomSessionAsync(session.RoomId, ct))
                        return Result<ServiceSessionResponse>.Conflict("Phòng chưa khả dụng để bắt đầu phiên.");
                }

                // 4b. Ghi trạng thái mới và mốc giờ thực tế (bắt đầu hoặc kết thúc).
                var now = UtcTime.Now();
                session.Status = target;
                session.UpdatedAt = now;
                if (target == ServiceSessionStatus.IN_PROGRESS)
                    session.StartedAt ??= now;
                else
                    session.FinishedAt ??= now;

                await serviceSessionRepository.SaveChangesAsync(ct);
            }

            // 5. Đồng bộ trạng thái cho dòng dịch vụ ở Booking.
            var detailStatus = target == ServiceSessionStatus.IN_PROGRESS
                ? BookingDetailStatus.WORKING
                : BookingDetailStatus.COMPLETED;
            var sync = await booking.SyncDetailStatusAsync(session.BookingDetailId,
                detailStatus, transaction.GetDbTransaction(), ct);
            if (sync.Status != BookingContractStatus.Success)
                return Result<ServiceSessionResponse>.Conflict(sync.Message ?? "Không thể đồng bộ dòng dịch vụ.");

            // 6. Xác nhận giao dịch.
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
            // 1. Chỉ tài khoản nhân viên.
            var staffId = currentUser.GetStaffId();
            if (!currentUser.HasStaffRole() || staffId is null)
                return Result<IReadOnlyList<MyServiceSessionResponse>>.Forbidden("Chỉ tài khoản nhân viên mới có quyền xem danh sách công việc được giao.");

            // 2. Kiểm tra khoảng ngày (mặc định quanh hôm nay).
            if (!PersonalDateWindow.TryRead(from, to, BusinessTime.Today, out var window, out var errors))
                return Result<IReadOnlyList<MyServiceSessionResponse>>.ValidationFailed(errors);

            // 3. Đọc các phiên được giao.
            var sessions = await serviceSessionRepository.GetActiveAssignedSessionsByStaffIdAsync(staffId.Value, window, ct);
            if (sessions.Count == 0)
                return Result<IReadOnlyList<MyServiceSessionResponse>>.Success(sessions);

            // 4. Kèm thông tin chăm sóc cho từng phiên (chỉ phiên của chính nhân viên, đã lọc ở bước 3).
            var detailIds = sessions.Select(s => s.BookingDetailId).Distinct().ToArray();
            var care = await LoadCareAsync(detailIds, ct);
            var enriched = new List<MyServiceSessionResponse>();
            foreach (var s in sessions)
                enriched.Add(s with { Care = care.GetValueOrDefault(s.BookingDetailId) });

            return Result<IReadOnlyList<MyServiceSessionResponse>>.Success(enriched);
        }

        // Nhân viên có phân công còn hiệu lực (chưa bị thu hồi) trên phiên hay không.
        private static bool IsAssignedTo(ServiceSession session, long? staffId)
        {
            if (staffId is null)
                return false;
            return session.StaffAssignments.Any(sa => sa.RevokedAt == null && sa.StaffId == staffId.Value);
        }

        // Nối họ tên nhân viên bằng dấu phẩy để đưa vào thông báo lỗi.
        private static string JoinNames(IEnumerable<Staff> staff) => string.Join(", ", staff.Select(st => st.FullName));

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

        // Chuyển dữ liệu phiên dịch vụ sang cấu trúc phản hồi HTTP; chỉ phiên dừng vì sự cố mới có phần incident.
        internal static ServiceSessionResponse ToResponse(
            ServiceSession session,
            string roomName,
            IReadOnlyList<long> assignedStaffIds)
        {
            SessionIncidentResponse? incident = null;
            if (session.Status == ServiceSessionStatus.INTERRUPTED)
                incident = new SessionIncidentResponse(
                    session.IncidentReason!, session.InterruptedAt!.Value, session.InterruptedByAccountId);

            return new(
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
                incident);
        }
    }
}
