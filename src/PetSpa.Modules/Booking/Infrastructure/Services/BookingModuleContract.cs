// Xử lý thao tác bàn giao dịch vụ, đồng bộ tiến độ và thanh toán lịch cho module khác.
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PetSpa.Modules.Booking.Application.Abstractions;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Booking.Infrastructure.Persistence;
using PetSpa.Modules.Booking.Infrastructure.Persistence.Repositories;
using PetSpa.Modules.Customer.Contracts;
using PetSpa.Modules.Resource.Contracts;
using BookingEntity = PetSpa.Modules.Booking.Domain.Entities.Booking;

namespace PetSpa.Modules.Booking.Infrastructure.Services;

internal sealed class BookingModuleContract(
    IBookingRepository reader, BookingDbContext readDb, ICustomerModule customers, IResourceModule resources) : IBookingModule
{
    // Ghép dòng dịch vụ với thú cưng (Customer) và tên dịch vụ (Resource) cho nhân viên thực hiện.
    public async Task<IReadOnlyList<BookingDetailCareContext>> GetDetailCareContextsAsync(
        IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct = default)
    {
        if (bookingDetailIds.Count == 0)
            return [];

        var rows = await readDb.BookingDetails.AsNoTracking()
            .Where(detail => bookingDetailIds.Contains(detail.Id))
            .Select(detail => new { detail.Id, detail.ServiceOptionsId, detail.Booking.PetId })
            .ToListAsync(ct);
        var pets = (await customers.GetPetCareInfosAsync(rows.Select(r => r.PetId).Distinct().ToArray(), ct))
            .ToDictionary(pet => pet.PetId);
        var services = (await resources.GetServiceOptionDescriptionsAsync(
                rows.Select(r => r.ServiceOptionsId).Distinct().ToArray(), ct))
            .ToDictionary(service => service.Id);

        return rows.Where(r => pets.ContainsKey(r.PetId) && services.ContainsKey(r.ServiceOptionsId))
            .OrderBy(r => r.Id)
            .Select(r => new BookingDetailCareContext(r.Id, pets[r.PetId].Name, pets[r.PetId].Species,
                pets[r.PetId].WeightKg, services[r.ServiceOptionsId].ServiceName, pets[r.PetId].SpecialNote))
            .ToArray();
    }

    // Đọc các nhóm đã bàn giao theo mã lịch hẹn để vận hành theo dõi.
    public async Task<IReadOnlyList<BookingSessionGroup>> GetCurrentSessionGroupsAsync(
        long afterBookingId, int limit, CancellationToken ct)
    {
        var bookings = await readDb.Set<BookingEntity>().AsNoTracking()
            .Where(booking => booking.Id > afterBookingId && booking.SessionsCreatedAt != null
                && (booking.Status == BookingStatus.CONFIRMED || booking.Status == BookingStatus.COMPLETED))
            .OrderBy(booking => booking.Id)
            .Take(limit)
            .Include(booking => booking.BookingDetails)
            .ToListAsync(ct);

        return bookings.Select(booking => new BookingSessionGroup(booking.Id, booking.Status, booking.SessionsCreatedAt,
            booking.HasCompleteHandoff() ? booking.HandedOffDetailIds! : [])).ToArray();
    }

    // Đọc lịch đã khóa và xác định các chi tiết có thể bàn giao hoặc đã bàn giao.
    public Task<BookingContractResult<BookingHandoffCandidate>> GetHandoffCandidateAsync(
        long bookingId, DbTransaction transaction, CancellationToken ct = default)
        => WithLockedBookingAsync(bookingId, transaction, (booking, _, _) =>
        {
            var result = CanStartHandoff(booking) || booking.HasCompleteHandoff()
                ? BookingContractResult<BookingHandoffCandidate>.Success(new(booking.Id, booking.PetId, booking.BookingTime,
                    SelectHandoffDetails(booking).OrderBy(detail => detail.Id).Select(ToSessionDetail).ToArray(),
                    booking.SessionsCreatedAt))
                : BookingContractResult<BookingHandoffCandidate>.Conflict("Lịch chưa đủ điều kiện bàn giao.");
            return Task.FromResult(result);
        }, ct);

    // Ghi mốc đã tạo phiên và tập chi tiết bàn giao trong giao dịch của module gọi.
    public Task<BookingContractResult<BookingHandoff>> MarkSessionsCreatedAsync(
        long bookingId, IReadOnlyCollection<long> bookingDetailIds, DbTransaction transaction, CancellationToken ct = default)
        => WithLockedBookingAsync(bookingId, transaction, async (booking, repository, token) =>
        {
            // Kiểm tra danh sách bàn giao có phần tử, không trùng và có mã hợp lệ.
            var selected = bookingDetailIds.ToHashSet();
            if (selected.Count == 0 || selected.Count != bookingDetailIds.Count || selected.Any(id => id <= 0))
                return BookingContractResult<BookingHandoff>.Conflict("Tập dòng bàn giao phải có ID hợp lệ và không trùng.");

            // Đối chiếu tập chi tiết đã bàn giao nếu yêu cầu được gửi lại.
            if (booking.SessionsCreatedAt.HasValue)
            {
                return booking.HasCompleteHandoff() && selected.SetEquals(booking.HandedOffDetailIds!)
                    ? BookingContractResult<BookingHandoff>.Success(ToHandoff(booking))
                    : BookingContractResult<BookingHandoff>.Conflict("Lịch đã bàn giao với tập dòng khác hoặc thiếu dữ liệu.");
            }
            // Kiểm tra lịch đủ điều kiện và tập chi tiết đúng với lịch.
            if (!CanStartHandoff(booking) || !selected.SetEquals(SelectHandoffDetails(booking).Select(d => d.Id)))
                return BookingContractResult<BookingHandoff>.Conflict("Bàn giao yêu cầu lịch CONFIRMED và đủ tập dòng còn hiệu lực.");

            // Ghi thời điểm bàn giao và danh sách chi tiết rồi lưu.
            var now = BookingEntity.UtcNow();
            booking.SessionsCreatedAt = now;
            booking.HandedOffDetailIds = selected.Order().ToArray();
            booking.UpdatedAt = now;
            await repository.SaveChangesAsync(token);
            return BookingContractResult<BookingHandoff>.Success(ToHandoff(booking));
        }, ct);

    // Đồng bộ tiến độ của phiên vào chi tiết lịch hẹn đã bàn giao.
    public Task<BookingContractResult<BookingSessionDetail>> SyncDetailStatusAsync(
        long bookingId, long bookingDetailId, BookingDetailStatus status, DbTransaction transaction,
        CancellationToken ct = default)
        => WithLockedBookingAsync(bookingId, transaction, async (booking, repository, token) =>
        {
            // Kiểm tra chi tiết đã được bàn giao và trạng thái đích được hỗ trợ.
            if (!booking.HasCompleteHandoff() || !booking.HandedOffDetailIds!.Contains(bookingDetailId))
                return BookingContractResult<BookingSessionDetail>.Conflict("Dòng dịch vụ không thuộc tập đã bàn giao của lịch.");
            if (status is not (BookingDetailStatus.WORKING or BookingDetailStatus.COMPLETED or BookingDetailStatus.CANCELLED))
                return BookingContractResult<BookingSessionDetail>.Conflict("Trạng thái đồng bộ không hợp lệ.");

            // Đọc chi tiết và kiểm tra quy tắc chuyển trạng thái.
            var detail = booking.BookingDetails.Single(d => d.Id == bookingDetailId);
            if (detail.Status == status)
                return BookingContractResult<BookingSessionDetail>.Success(ToSessionDetail(detail));
            if (booking.Status != BookingStatus.CONFIRMED || !CanSync(detail.Status, status))
                return BookingContractResult<BookingSessionDetail>.Conflict("Dòng dịch vụ không thể chuyển sang trạng thái yêu cầu.");

            // Lưu tiến độ mới của chi tiết và cập nhật thời điểm sửa lịch.
            detail.Status = status;
            booking.UpdatedAt = BookingEntity.UtcNow();
            await repository.SaveChangesAsync(token);
            return BookingContractResult<BookingSessionDetail>.Success(ToSessionDetail(detail));
        }, ct);

    // Đọc lịch hẹn và trả các chi tiết đủ điều kiện tính tiền.
    public async Task<BookingContractResult<BillableBooking>> GetBillableBookingAsync(
        long bookingId, CancellationToken ct = default)
    {
        var booking = await reader.GetByIdAsync(bookingId, ct);
        return booking is null ? BookingContractResult<BillableBooking>.NotFound() : GetBillableResult(booking);
    }

    // Đánh dấu lịch đã thanh toán trong giao dịch của module gọi.
    public Task<BookingContractResult<BillableBooking>> MarkPaidAsync(
        long bookingId, DbTransaction transaction, CancellationToken ct = default)
        => WithLockedBookingAsync(bookingId, transaction, async (booking, repository, token) =>
        {
            // Chỉ lần thu mới từ Billing được chuyển lịch từ COMPLETED sang PAID.
            var billable = GetBillableResult(booking);
            if (billable.Status != BookingContractStatus.Success)
                return billable;

            // Đánh dấu lịch đã thanh toán và trả lại dữ liệu tính tiền.
            booking.Status = BookingStatus.PAID;
            booking.UpdatedAt = BookingEntity.UtcNow();
            await repository.SaveChangesAsync(token);
            return BookingContractResult<BillableBooking>.Success(billable.Value! with { Status = booking.Status });
        }, ct);

    // Dùng giao dịch PostgreSQL của module gọi để khóa lịch hẹn trước khi xử lý.
    private static async Task<BookingContractResult<T>> WithLockedBookingAsync<T>(
        long bookingId, DbTransaction transaction,
        Func<BookingEntity, IBookingRepository, CancellationToken, Task<BookingContractResult<T>>> action,
        CancellationToken ct)
    {
        // Xác minh giao dịch được mở trên kết nối Npgsql.
        if (transaction is not NpgsqlTransaction { Connection: NpgsqlConnection connection })
            throw new ArgumentException("An active PostgreSQL transaction is required.", nameof(transaction));

        // Tạo DbContext tham gia cùng giao dịch của module gọi.
        var options = new DbContextOptionsBuilder<BookingDbContext>().UseNpgsql(connection).Options;
        await using var db = new BookingDbContext(options);
        await using var enlisted = await db.Database.UseTransactionAsync(transaction, ct);
        // Lấy khóa lịch hẹn trước khi chạy thao tác nghiệp vụ.
        var repository = new BookingRepository(db);
        var booking = await repository.GetForUpdateAsync(bookingId, ct);
        return booking is null ? BookingContractResult<T>.NotFound() : await action(booking, repository, ct);
    }

    // Kiểm tra lịch đã xác nhận, chưa bàn giao và chỉ có chi tiết chờ thực hiện hoặc đã hủy.
    private static bool CanStartHandoff(BookingEntity booking)
        => booking.Status == BookingStatus.CONFIRMED && booking.SessionsCreatedAt is null
            && !booking.LegacyHandoffNeedsReview
            && booking.BookingDetails.Any(d => d.Status == BookingDetailStatus.ASSIGNED)
            && booking.BookingDetails.All(d => d.Status is BookingDetailStatus.ASSIGNED or BookingDetailStatus.CANCELLED);

    // Lấy các chi tiết đã bàn giao, hoặc các chi tiết còn chờ nếu chưa bàn giao.
    private static IEnumerable<BookingDetail> SelectHandoffDetails(BookingEntity booking)
        => booking.HandedOffDetailIds is { } ids
            ? booking.BookingDetails.Where(d => ids.Contains(d.Id))
            : booking.BookingDetails.Where(d => d.Status == BookingDetailStatus.ASSIGNED);

    // Kiểm tra cặp trạng thái nguồn và đích khi đồng bộ tiến độ chi tiết.
    private static bool CanSync(BookingDetailStatus current, BookingDetailStatus next)
        => current == BookingDetailStatus.ASSIGNED
            || (current == BookingDetailStatus.WORKING && next == BookingDetailStatus.COMPLETED);

    // Chuyển chi tiết lịch hẹn sang dữ liệu đồng bộ phiên.
    private static BookingSessionDetail ToSessionDetail(BookingDetail detail)
        => new(detail.Id, detail.ServiceOptionsId, detail.Status);

    // Đóng gói thông tin bàn giao và danh sách mã chi tiết đã bàn giao.
    private static BookingHandoff ToHandoff(BookingEntity booking)
        => new(booking.Id, booking.SessionsCreatedAt!.Value, booking.HandedOffDetailIds!.ToArray());

    // Kiểm tra điều kiện tính tiền và xuất các dòng dịch vụ đã hoàn tất.
    private static BookingContractResult<BillableBooking> GetBillableResult(BookingEntity booking)
    {
        if (booking.Status != BookingStatus.COMPLETED || !booking.HasCompleteHandoff())
            return BookingContractResult<BillableBooking>.Conflict("Lịch chưa chốt đủ các dòng đã bàn giao.");

        var details = booking.BookingDetails.Where(d => d.Status == BookingDetailStatus.COMPLETED)
            .OrderBy(d => d.Id).Select(d => new BillableBookingDetail(d.Id, d.ServiceOptionsId, d.UnitPrice)).ToArray();
        return details.Length == 0 || booking.BookingDetails.Any(d => d.Status is not (BookingDetailStatus.COMPLETED or BookingDetailStatus.CANCELLED))
            ? BookingContractResult<BillableBooking>.Conflict("Lịch không có đủ kết quả dịch vụ để lập hóa đơn.")
            : BookingContractResult<BillableBooking>.Success(new(booking.Id, booking.CustomerId, booking.Status, details));
    }
}
