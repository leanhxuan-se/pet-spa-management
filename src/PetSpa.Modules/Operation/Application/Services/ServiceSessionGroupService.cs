// Xử lý bàn giao lịch hẹn thành nhóm phiên và theo dõi tiến độ nhóm.
using System.Security.Claims;
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Billing.Contracts;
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

namespace PetSpa.Modules.Operation.Application.Services;

internal sealed class ServiceSessionGroupService(
    IServiceSessionRepository sessions, IBookingModule booking, IBillingModule billing)
{
    // Bàn giao: tạo mỗi dòng dịch vụ của lịch hẹn một phiên (phòng + khung giờ dự kiến).
    // Phiên ở Operation và mốc bàn giao ở Booking được ghi trong cùng một giao dịch.
    public async Task<Result<ServiceSessionGroupResponse>> CreateAsync(CreateServiceSessionGroupRequest request,
        ClaimsPrincipal currentUser, CancellationToken ct)
    {
        // 1. Chỉ quầy (lễ tân, quản lý) được bàn giao.
        if (!currentUser.CanManageOperations())
            return Result<ServiceSessionGroupResponse>.Forbidden("Chỉ nhân sự điều phối được bàn giao lịch.");

        if (request.BookingId <= 0 || request.Items is null || request.Items.Count == 0)
            return Result<ServiceSessionGroupResponse>.BadRequest("bookingId", "Cần mã lịch hợp lệ và ít nhất một dòng dịch vụ.");

        // 2. Kiểm tra từng dòng gửi lên và dựng sẵn phiên (chưa lưu).
        var group = new List<ServiceSession>();
        var detailIds = new HashSet<long>();
        foreach (var item in request.Items)
        {
            var hasValidIds = item is not null && item.BookingDetailId > 0 && item.RoomId > 0;
            if (!hasValidIds || item!.ExpectedStartAt is null || item.ExpectedFinishAt is null)
                return Result<ServiceSessionGroupResponse>.BadRequest("items", "Mỗi dòng cần mã dịch vụ, mã phòng và hai mốc giờ hợp lệ.");

            var startUtc = ToDatabaseUtc(item.ExpectedStartAt.Value);
            var finishUtc = ToDatabaseUtc(item.ExpectedFinishAt.Value);
            // HashSet.Add trả false khi mã đã có trong tập, tức là mã dòng bị gửi trùng.
            var isDuplicate = !detailIds.Add(item.BookingDetailId);
            if (startUtc >= finishUtc || isDuplicate)
                return Result<ServiceSessionGroupResponse>.BadRequest("items", "Khoảng giờ phải tăng dần và mã dòng dịch vụ không được trùng.");

            group.Add(new ServiceSession
            {
                BookingDetailId = item.BookingDetailId,
                RoomId = item.RoomId,
                ExpectedStartAt = startUtc,
                ExpectedFinishAt = finishUtc
            });
        }

        // 3. Mở giao dịch chung rồi hỏi Booking các dòng cần bàn giao của lịch.
        await using var transaction = await sessions.BeginWriteAsync(ct);
        var dbTransaction = transaction.GetDbTransaction();
        var candidate = await booking.GetHandoffCandidateAsync(request.BookingId, dbTransaction, ct);
        if (candidate.Status == BookingContractStatus.NotFound)
            return Result<ServiceSessionGroupResponse>.NotFound(candidate.Message!);

        // 4. Các dòng gửi lên phải đúng và đủ bằng các dòng của lịch.
        var handoff = candidate.Value;
        if (handoff is null || !detailIds.SetEquals(handoff.Details.Select(detail => detail.BookingDetailId)))
            return Result<ServiceSessionGroupResponse>.Conflict(candidate.Message ?? "Cần bàn giao đúng và đủ các dòng của lịch.");

        // 5. Lịch đã bàn giao rồi (yêu cầu gửi lại): trả nhóm phiên đã tạo trước đó.
        if (handoff.SessionsCreatedAt.HasValue)
        {
            var handedOffIds = handoff.Details.Select(detail => detail.BookingDetailId).ToArray();
            var existing = await sessions.GetByBookingDetailIdsAsync(handedOffIds, ct);
            if (!detailIds.SetEquals(existing.Select(session => session.BookingDetailId)))
                return Result<ServiceSessionGroupResponse>.Conflict("Nhóm phiên đã bàn giao thiếu dữ liệu.");

            return Result<ServiceSessionGroupResponse>.Success(
                ToResponse(request.BookingId, handoff.SessionsCreatedAt.Value, existing));
        }

        // 6. Các dòng chưa được có phiên nào.
        if (await sessions.HasSessionsForDetailsAsync(detailIds.ToArray(), ct))
            return Result<ServiceSessionGroupResponse>.Conflict("Đã có phiên cho dòng dịch vụ. Cần đối chiếu dữ liệu bàn giao.");

        // 7. Khóa và kiểm tra từng phòng (theo mã tăng dần): phòng khả dụng, các phiên trong nhóm không chồng giờ nhau
        //    và không chồng giờ với phiên đã có trong DB.
        var roomNames = new Dictionary<long, string>();
        foreach (var roomPlan in group.GroupBy(session => session.RoomId).OrderBy(plan => plan.Key))
        {
            var room = await sessions.GetRoomForUpdateAsync(roomPlan.Key, ct);
            if (room is null || room.Status != RoomStatus.AVAILABLE)
                return Result<ServiceSessionGroupResponse>.Conflict($"Phòng {roomPlan.Key} không khả dụng.");
            roomNames.Add(room.Id, room.RoomName);

            // Sắp các phiên của phòng theo giờ bắt đầu; phiên sau phải bắt đầu khi phiên trước đã xong.
            DateTime? previousFinish = null;
            foreach (var session in roomPlan.OrderBy(session => session.ExpectedStartAt))
            {
                var startUtc = session.ExpectedStartAt!.Value;
                var finishUtc = session.ExpectedFinishAt!.Value;
                var overlapsPrevious = previousFinish.HasValue && startUtc < previousFinish.Value;
                if (overlapsPrevious ||
                    await sessions.HasOverlappingRoomSessionAsync(room.Id, startUtc, finishUtc, 0, ct))
                    return Result<ServiceSessionGroupResponse>.Conflict($"Phòng '{room.RoomName}' có phiên trùng khung giờ.");

                previousFinish = finishUtc;
            }
        }

        // 8. Lưu các phiên.
        var now = UtcTime.Now();
        foreach (var session in group)
        {
            session.CreatedAt = now;
            session.UpdatedAt = now;
        }
        sessions.AddRange(group);
        await sessions.SaveChangesAsync(ct);

        // 9. Nhờ Booking ghi mốc đã bàn giao trong cùng giao dịch; Booking từ chối thì không commit gì cả.
        var marked = await booking.MarkSessionsCreatedAsync(request.BookingId, detailIds, dbTransaction, ct);
        if (marked.Value is null)
            return Result<ServiceSessionGroupResponse>.Conflict(marked.Message ?? "Không thể ghi nhận bàn giao lịch.");

        // 10. Xác nhận giao dịch và trả nhóm phiên vừa tạo.
        await transaction.CommitAsync(ct);
        var createdSessions = group
            .OrderBy(session => session.BookingDetailId)
            .Select(session => ServiceSessionService.ToResponse(session, roomNames[session.RoomId], []))
            .ToArray();
        return Result<ServiceSessionGroupResponse>.Created(
            new(request.BookingId, marked.Value.SessionsCreatedAt, createdSessions));
    }

    // Đọc trang nhóm phiên hiện tại, ghép lịch hẹn với các phiên dịch vụ.
    // D-25: chỉ đọc các phiên còn trong hàng chờ, nên số lần gọi database cố định, không phụ thuộc độ dài lịch sử.
    public async Task<Result<CurrentServiceSessionPage>> GetCurrentAsync(long? afterBookingId, int? pageSize,
        ClaimsPrincipal currentUser, CancellationToken ct)
    {
        // 1. Kiểm tra quyền và tham số phân trang.
        if (!currentUser.CanManageOperations())
            return Result<CurrentServiceSessionPage>.Forbidden("Chỉ nhân sự điều phối được xem nhóm phiên hiện tại.");

        var invalidCursor = afterBookingId.HasValue && afterBookingId.Value <= 0;
        var invalidSize = pageSize.HasValue && (pageSize.Value < 1 || pageSize.Value > 100);
        if (invalidCursor || invalidSize)
            return Result<CurrentServiceSessionPage>.BadRequest("pagination", "Mốc phân trang phải dương và pageSize trong khoảng 1–100.");

        var size = pageSize ?? 20;
        var cursor = afterBookingId ?? 0;

        // 2. Đọc các phiên còn trong hàng chờ.
        var open = await sessions.GetOpenQueueSessionsAsync(ct);
        if (open.Count == 0)
            return Result<CurrentServiceSessionPage>.Success(new([], null));

        // 3. Hỏi Booking nhóm bàn giao của từng dòng, hỏi Billing hóa đơn của từng lịch (mỗi module một lần).
        var openDetailIds = open.Select(session => session.BookingDetailId).ToArray();
        var groupOfDetail = await booking.GetSessionGroupsByDetailIdsAsync(openDetailIds, ct);

        var bookingIds = groupOfDetail.Values.Select(group => group.BookingId).Distinct().ToArray();
        var invoiceStates = await billing.GetActiveInvoiceStatesAsync(bookingIds, ct);
        var invoices = invoiceStates.ToDictionary(state => state.BookingId);

        // 4. Phân loại: phiên mà Booking không còn biết dòng dịch vụ thì đóng luôn (không bao giờ hiện nữa).
        var toClose = new List<long>();
        var known = new List<OpenQueueSession>();
        foreach (var session in open)
        {
            if (groupOfDetail.ContainsKey(session.BookingDetailId))
                known.Add(session);
            else
                toClose.Add(session.BookingDetailId);
        }

        // 5. Các phiên còn lại gom theo lịch hẹn; mỗi nhóm được quyết định Hiện / Ẩn / Đóng.
        var shown = new List<BookingSessionGroup>();
        foreach (var members in known.GroupBy(session => groupOfDetail[session.BookingDetailId].BookingId))
        {
            var group = groupOfDetail[members.First().BookingDetailId];
            var statuses = members.Select(session => session.Status).ToArray();
            var decision = CurrentSessionQueue.Classify(group, statuses, invoices.GetValueOrDefault(group.BookingId));

            if (decision == QueueDecision.Close)
                toClose.AddRange(members.Select(session => session.BookingDetailId));
            else if (decision == QueueDecision.Show && group.BookingId > cursor)
                shown.Add(group);
        }

        // 6. Ghi nhận nhóm đã xong để lần hỏi sau bỏ qua; câu lệnh chạy lại không đổi gì nên không cần khóa.
        if (toClose.Count > 0)
            await sessions.CloseQueueAsync(toClose, UtcTime.Now(), ct);

        // 7. Sắp theo mã lịch, cắt theo kích thước trang và tạo cursor cho trang sau.
        var ordered = shown.OrderBy(group => group.BookingId).ToArray();
        var page = ordered.Take(size).ToArray();
        if (page.Length == 0)
            return Result<CurrentServiceSessionPage>.Success(new([], null));

        long? nextCursor = null;
        if (ordered.Length > size)
            nextCursor = page[^1].BookingId;

        // 8. Đọc mọi phiên của các dòng đã bàn giao trong trang, rồi gom phiên theo lịch hẹn.
        var bookingOfDetail = new Dictionary<long, long>();
        foreach (var group in page)
        {
            foreach (var detailId in group.HandedOffDetailIds)
                bookingOfDetail.Add(detailId, group.BookingId);
        }

        var rows = await sessions.GetByBookingDetailIdsAsync(bookingOfDetail.Keys.ToArray(), ct);
        var sessionsOfBooking = rows.ToLookup(session => bookingOfDetail[session.BookingDetailId]);

        // 9. Tính trạng thái của từng nhóm trong trang.
        var items = page
            .Select(group => ToCurrentGroup(group, sessionsOfBooking[group.BookingId].ToArray()))
            .ToArray();
        return Result<CurrentServiceSessionPage>.Success(new(items, nextCursor));
    }

    // Tổng hợp số phiên theo trạng thái và xác định quầy đã có thể chốt lịch hoặc lập hóa đơn chưa.
    internal static CurrentServiceSessionGroup ToCurrentGroup(BookingSessionGroup group, ServiceSession[] rows)
    {
        // 1. Đếm số phiên ở mỗi trạng thái.
        var waiting = rows.Count(session => session.Status == ServiceSessionStatus.WAITING);
        var inProgress = rows.Count(session => session.Status == ServiceSessionStatus.IN_PROGRESS);
        var completed = rows.Count(session => session.Status == ServiceSessionStatus.COMPLETED);
        var cancelled = rows.Count(session => session.Status == ServiceSessionStatus.CANCELLED);
        var interrupted = rows.Count(session => session.Status == ServiceSessionStatus.INTERRUPTED);

        // 2. Nhóm "đã xong" khi: có dòng bàn giao, không còn phiên chờ hay đang làm,
        //    và mỗi dòng đã bàn giao có đúng một phiên.
        var handedOff = group.HandedOffDetailIds;
        var noPendingWork = waiting == 0 && inProgress == 0;
        var oneSessionPerDetail = handedOff.Count == rows.Length
            && handedOff.ToHashSet().SetEquals(rows.Select(session => session.BookingDetailId));
        var finished = handedOff.Count > 0 && noPendingWork && oneSessionPerDetail;

        // 3. Nhóm xong và lịch còn CONFIRMED thì chốt được lịch.
        //    D-24: lịch đã check-in không hủy được, nên nhóm đã kết thúc luôn được chốt, kể cả khi mọi phiên dừng vì sự cố.
        var canCompleteBooking = finished && group.Status == BookingStatus.CONFIRMED;

        // 4. Lịch đã chốt và có ít nhất một phiên hoàn tất thì lập được hóa đơn.
        var canCreateInvoice = finished && completed > 0 && group.Status == BookingStatus.COMPLETED;

        return new CurrentServiceSessionGroup(
            group.BookingId, group.Status, group.SessionsCreatedAt,
            waiting, inProgress, completed, cancelled, interrupted,
            canCompleteBooking, canCreateInvoice,
            rows.Select(ServiceSessionService.ToResponse).ToArray());
    }

    // Ánh xạ nhóm phiên vừa bàn giao sang phản hồi HTTP.
    private static ServiceSessionGroupResponse ToResponse(long bookingId, DateTime createdAt,
        IEnumerable<ServiceSession> rows)
    {
        var sessionResponses = rows
            .OrderBy(session => session.BookingDetailId)
            .Select(ServiceSessionService.ToResponse)
            .ToArray();
        return new(bookingId, createdAt, sessionResponses);
    }

    // Đổi giờ client gửi lên về UTC rồi làm tròn theo độ chính xác của DB.
    private static DateTime ToDatabaseUtc(DateTime value) => UtcTime.AtDatabasePrecision(UtcTime.Normalize(value));
}
