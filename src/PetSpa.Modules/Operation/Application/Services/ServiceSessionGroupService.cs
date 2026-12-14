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

namespace PetSpa.Modules.Operation.Application.Services;

internal sealed class ServiceSessionGroupService(
    IServiceSessionRepository sessions, IBookingModule booking, IBillingModule billing)
{
    // Tạo nhóm phiên từ lịch hẹn đã đủ điều kiện bàn giao.
    public async Task<Result<ServiceSessionGroupResponse>> CreateAsync(CreateServiceSessionGroupRequest request,
        ClaimsPrincipal currentUser, CancellationToken ct)
    {
        // Kiểm tra quyền điều phối và dữ liệu nhóm phiên.
        if (!currentUser.CanManageOperations())
            return Result<ServiceSessionGroupResponse>.Forbidden("Chỉ nhân sự điều phối được bàn giao lịch.");

        if (request.BookingId <= 0 || request.Items is not { Count: > 0 })
            return Result<ServiceSessionGroupResponse>.BadRequest("bookingId", "Cần mã lịch hợp lệ và ít nhất một dòng dịch vụ.");

        // Ghép mỗi chi tiết đặt lịch với phòng và khung giờ dự kiến.
        var group = new List<ServiceSession>();
        var detailIds = new HashSet<long>();
        foreach (var item in request.Items)
        {
            if (item is null || item.BookingDetailId <= 0 || item.RoomId <= 0
                || item.ExpectedStartAt is not { } start || item.ExpectedFinishAt is not { } finish)
                return Result<ServiceSessionGroupResponse>.BadRequest("items", "Mỗi dòng cần mã dịch vụ, mã phòng và hai mốc giờ hợp lệ.");

            var startUtc = NormalizeUtc(start);
            var finishUtc = NormalizeUtc(finish);
            if (startUtc >= finishUtc || !detailIds.Add(item.BookingDetailId))
                return Result<ServiceSessionGroupResponse>.BadRequest("items", "Khoảng giờ phải tăng dần và mã dòng dịch vụ không được trùng.");

            group.Add(new ServiceSession
            {
                BookingDetailId = item.BookingDetailId,
                RoomId = item.RoomId,
                ExpectedStartAt = startUtc,
                ExpectedFinishAt = finishUtc
            });
        }

        // Mở giao dịch chung và lấy thông tin bàn giao của lịch hẹn.
        await using var transaction = await sessions.BeginWriteAsync(ct);
        var dbTransaction = transaction.GetDbTransaction();
        var candidate = await booking.GetHandoffCandidateAsync(request.BookingId, dbTransaction, ct);
        if (candidate.Status == BookingContractStatus.NotFound)
            return Result<ServiceSessionGroupResponse>.NotFound(candidate.Message!);
        if (candidate.Value is not { } handoff || !detailIds.SetEquals(handoff.Details.Select(detail => detail.BookingDetailId)))
            return Result<ServiceSessionGroupResponse>.Conflict(candidate.Message ?? "Cần bàn giao đúng và đủ các dòng của lịch.");

        // Trả nhóm đã tạo nếu yêu cầu lặp khớp kết quả trước.
        if (handoff.SessionsCreatedAt is { } createdAt)
        {
            var existing = await sessions.GetByBookingDetailIdsAsync(
                handoff.Details.Select(detail => detail.BookingDetailId).ToArray(), ct);
            if (!detailIds.SetEquals(existing.Select(session => session.BookingDetailId)))
                return Result<ServiceSessionGroupResponse>.Conflict("Nhóm phiên đã bàn giao thiếu dữ liệu.");

            return Result<ServiceSessionGroupResponse>.Success(ToResponse(request.BookingId, createdAt, existing));
        }

        // Kiểm tra chi tiết chưa có phiên và phòng đáp ứng lịch dự kiến.
        if (await sessions.HasSessionsForDetailsAsync(detailIds.ToArray(), ct))
            return Result<ServiceSessionGroupResponse>.Conflict("Đã có phiên cho dòng dịch vụ. Cần đối chiếu dữ liệu bàn giao.");

        var roomNames = new Dictionary<long, string>();
        foreach (var roomPlan in group.GroupBy(session => session.RoomId))
        {
            var room = await sessions.GetRoomByIdAsync(roomPlan.Key, ct);
            if (room is null || room.Status != RoomStatus.AVAILABLE)
                return Result<ServiceSessionGroupResponse>.Conflict($"Phòng {roomPlan.Key} không khả dụng.");

            roomNames.Add(room.Id, room.RoomName);
            DateTime? previousFinish = null;
            foreach (var session in roomPlan.OrderBy(session => session.ExpectedStartAt))
            {
                var startUtc = session.ExpectedStartAt!.Value;
                var finishUtc = session.ExpectedFinishAt!.Value;
                if (startUtc < previousFinish ||
                    await sessions.HasOverlappingRoomSessionAsync(room.Id, startUtc, finishUtc, 0, ct))
                    return Result<ServiceSessionGroupResponse>.Conflict($"Phòng '{room.RoomName}' có phiên trùng khung giờ.");

                previousFinish = finishUtc;
            }
        }

        // Ghi các phiên, đánh dấu lịch đã bàn giao rồi xác nhận giao dịch chung.
        var now = NormalizeUtc(DateTime.UtcNow);
        foreach (var session in group)
        {
            session.CreatedAt = now;
            session.UpdatedAt = now;
        }
        sessions.AddRange(group);
        await sessions.SaveChangesAsync(ct);
        var marked = await booking.MarkSessionsCreatedAsync(request.BookingId, detailIds, dbTransaction, ct);
        if (marked.Value is not { } saved)
            return Result<ServiceSessionGroupResponse>.Conflict(marked.Message ?? "Không thể ghi nhận bàn giao lịch.");

        await transaction.CommitAsync(ct);
        var createdSessions = group.OrderBy(session => session.BookingDetailId)
            .Select(session => ServiceSessionService.ToResponse(session, roomNames[session.RoomId], [])).ToArray();
        return Result<ServiceSessionGroupResponse>.Created(new(request.BookingId, saved.SessionsCreatedAt, createdSessions));
    }

    // Đọc trang nhóm phiên hiện tại, ghép lịch hẹn với các phiên dịch vụ.
    // D-25: chỉ đọc các phiên còn trong hàng chờ, nên số lần gọi database cố định, không phụ thuộc độ dài lịch sử.
    public async Task<Result<CurrentServiceSessionPage>> GetCurrentAsync(long? afterBookingId, int? pageSize,
        ClaimsPrincipal currentUser, CancellationToken ct)
    {
        // Kiểm tra quyền và giới hạn của bộ lọc phân trang.
        if (!currentUser.CanManageOperations())
            return Result<CurrentServiceSessionPage>.Forbidden("Chỉ nhân sự điều phối được xem nhóm phiên hiện tại.");

        if (afterBookingId is <= 0 || pageSize is < 1 or > 100)
            return Result<CurrentServiceSessionPage>.BadRequest("pagination", "Mốc phân trang phải dương và pageSize trong khoảng 1–100.");

        var size = pageSize ?? 20;
        var cursor = afterBookingId ?? 0;

        // Ghép phiên còn mở với nhóm bàn giao (Booking) và hóa đơn hiệu lực (Billing), mỗi module hỏi một lần.
        var open = await sessions.GetOpenQueueSessionsAsync(ct);
        if (open.Count == 0)
            return Result<CurrentServiceSessionPage>.Success(new([], null));

        var groupOfDetail = await booking.GetSessionGroupsByDetailIdsAsync(
            open.Select(session => session.BookingDetailId).ToArray(), ct);
        var invoices = (await billing.GetActiveInvoiceStatesAsync(
                groupOfDetail.Values.Select(group => group.BookingId).Distinct().ToArray(), ct))
            .ToDictionary(state => state.BookingId);

        // Phân loại từng nhóm; phiên không còn dòng dịch vụ ở Booking không bao giờ hiện nên đóng luôn.
        var toClose = open.Where(session => !groupOfDetail.ContainsKey(session.BookingDetailId))
            .Select(session => session.BookingDetailId).ToList();
        var shown = new List<BookingSessionGroup>();
        foreach (var members in open.Where(session => groupOfDetail.ContainsKey(session.BookingDetailId))
                     .GroupBy(session => groupOfDetail[session.BookingDetailId].BookingId))
        {
            var group = groupOfDetail[members.First().BookingDetailId];
            var decision = CurrentSessionQueue.Classify(group, members.Select(session => session.Status).ToArray(),
                invoices.GetValueOrDefault(group.BookingId));
            if (decision == QueueDecision.Close)
                toClose.AddRange(members.Select(session => session.BookingDetailId));
            else if (decision == QueueDecision.Show && group.BookingId > cursor)
                shown.Add(group);
        }

        // Ghi nhận nhóm đã xong để lần hỏi sau bỏ qua; câu lệnh chạy lại không đổi gì nên không cần khóa.
        if (toClose.Count > 0)
            await sessions.CloseQueueAsync(toClose, NormalizeUtc(DateTime.UtcNow), ct);

        // Cắt theo kích thước trang và tạo cursor tiếp theo.
        var ordered = shown.OrderBy(group => group.BookingId).ToArray();
        var page = ordered.Take(size).ToArray();
        var nextCursor = ordered.Length > size ? page[^1].BookingId : (long?)null;
        if (page.Length == 0)
            return Result<CurrentServiceSessionPage>.Success(new([], null));

        // Ghép các phiên theo chi tiết đã bàn giao của từng lịch để tính trạng thái nhóm.
        var bookingOfDetail = page.SelectMany(group => group.HandedOffDetailIds.Select(detailId => (detailId, group.BookingId)))
            .ToDictionary(pair => pair.detailId, pair => pair.BookingId);
        var rows = await sessions.GetByBookingDetailIdsAsync(bookingOfDetail.Keys.ToArray(), ct);
        var byBooking = rows.ToLookup(session => bookingOfDetail[session.BookingDetailId]);
        var items = page.Select(group => ToCurrentGroup(group, byBooking[group.BookingId].ToArray())).ToArray();
        return Result<CurrentServiceSessionPage>.Success(new(items, nextCursor));
    }

    // Tổng hợp số phiên theo trạng thái và xác định nhóm đã sẵn sàng hoàn tất.
    internal static CurrentServiceSessionGroup ToCurrentGroup(BookingSessionGroup group, ServiceSession[] rows)
    {
        // Đếm số phiên ở mỗi trạng thái.
        var waiting = rows.Count(session => session.Status == ServiceSessionStatus.WAITING);
        var inProgress = rows.Count(session => session.Status == ServiceSessionStatus.IN_PROGRESS);
        var completed = rows.Count(session => session.Status == ServiceSessionStatus.COMPLETED);
        var cancelled = rows.Count(session => session.Status == ServiceSessionStatus.CANCELLED);
        var interrupted = rows.Count(session => session.Status == ServiceSessionStatus.INTERRUPTED);
        // Đối chiếu các chi tiết đã bàn giao để xác định nhóm sẵn sàng.
        var ready = group.HandedOffDetailIds.Count > 0 && waiting == 0 && inProgress == 0
            && group.HandedOffDetailIds.Count == rows.Length
            && group.HandedOffDetailIds.ToHashSet().SetEquals(rows.Select(session => session.BookingDetailId));

        // D-24: lịch đã check-in không hủy được, nên nhóm đã kết thúc luôn được chốt, kể cả khi mọi phiên dừng vì sự cố.
        return new(group.BookingId, group.Status, group.SessionsCreatedAt, waiting, inProgress, completed, cancelled, interrupted,
            ready && group.Status == BookingStatus.CONFIRMED,
            ready && completed > 0 && group.Status == BookingStatus.COMPLETED,
            rows.Select(ServiceSessionService.ToResponse).ToArray());
    }

    // Ánh xạ nhóm phiên vừa bàn giao sang phản hồi HTTP.
    private static ServiceSessionGroupResponse ToResponse(long bookingId, DateTime createdAt,
        IEnumerable<ServiceSession> rows) => new(bookingId, createdAt, rows.OrderBy(session => session.BookingDetailId)
            .Select(ServiceSessionService.ToResponse).ToArray());

    // Đưa thời điểm về UTC để so sánh và lưu thống nhất.
    private static DateTime NormalizeUtc(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local
            ? value.ToUniversalTime()
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc.AddTicks(-(utc.Ticks % 10));
    }
}
