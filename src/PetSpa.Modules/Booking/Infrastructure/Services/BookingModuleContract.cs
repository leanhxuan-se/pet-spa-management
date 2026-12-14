// Xử lý thao tác bàn giao dịch vụ, đồng bộ tiến độ và cung cấp dữ liệu tính tiền cho module khác.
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

    // Ánh xạ mỗi mã dòng dịch vụ sang nhóm bàn giao của lịch chứa nó để vận hành theo dõi (D-25).
    // Operation chỉ hỏi các dòng còn trong hàng chờ của mình nên số lịch đọc ra luôn nhỏ.
    public async Task<IReadOnlyDictionary<long, BookingSessionGroup>> GetSessionGroupsByDetailIdsAsync(
        IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct)
    {
        if (bookingDetailIds.Count == 0)
            return new Dictionary<long, BookingSessionGroup>();

        var ids = bookingDetailIds.ToArray();
        var bookings = await readDb.Set<BookingEntity>().AsNoTracking()
            .Where(booking => booking.BookingDetails.Any(detail => ids.Contains(detail.Id)))
            .Include(booking => booking.BookingDetails)
            .ToListAsync(ct);

        var requested = ids.ToHashSet();
        return bookings
            .SelectMany(booking =>
            {
                var group = new BookingSessionGroup(booking.Id, booking.Status, booking.SessionsCreatedAt,
                    booking.HasCompleteHandoff() ? booking.HandedOffDetailIds() : []);
                return booking.BookingDetails.Where(detail => requested.Contains(detail.Id))
                    .Select(detail => KeyValuePair.Create(detail.Id, group));
            })
            .ToDictionary();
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
                return booking.HasCompleteHandoff() && selected.SetEquals(booking.HandedOffDetailIds())
                    ? BookingContractResult<BookingHandoff>.Success(ToHandoff(booking))
                    : BookingContractResult<BookingHandoff>.Conflict("Lịch đã bàn giao với tập dòng khác hoặc thiếu dữ liệu.");
            }
            // Kiểm tra lịch đủ điều kiện và tập chi tiết đúng với lịch.
            if (!CanStartHandoff(booking) || !selected.SetEquals(SelectHandoffDetails(booking).Select(d => d.Id)))
                return BookingContractResult<BookingHandoff>.Conflict("Bàn giao yêu cầu lịch CONFIRMED và đủ tập dòng còn hiệu lực.");

            // Ghi thời điểm bàn giao cho lịch và từng chi tiết được bàn giao rồi lưu.
            var now = BookingEntity.UtcNow();
            booking.SessionsCreatedAt = now;
            foreach (var detail in booking.BookingDetails.Where(d => selected.Contains(d.Id)))
                detail.HandedOffAt = now;
            booking.UpdatedAt = now;
            await repository.SaveChangesAsync(token);
            return BookingContractResult<BookingHandoff>.Success(ToHandoff(booking));
        }, ct);

    // Đồng bộ tiến độ của phiên vào chi tiết lịch hẹn đã bàn giao; lịch được xác định từ chi tiết.
    public Task<BookingContractResult<BookingSessionDetail>> SyncDetailStatusAsync(
        long bookingDetailId, BookingDetailStatus status, DbTransaction transaction,
        CancellationToken ct = default)
        => WithLockedBookingAsync(
            db => db.BookingDetails.Where(d => d.Id == bookingDetailId).Select(d => (long?)d.BookingId).SingleOrDefaultAsync(ct),
            transaction, async (booking, repository, token) =>
        {
            // Kiểm tra chi tiết đã được bàn giao và trạng thái đích được hỗ trợ.
            var detail = booking.BookingDetails.SingleOrDefault(d => d.Id == bookingDetailId);
            if (!booking.HasCompleteHandoff() || detail?.HandedOffAt is null)
                return BookingContractResult<BookingSessionDetail>.Conflict("Dòng dịch vụ không thuộc tập đã bàn giao của lịch.");
            if (status is not (BookingDetailStatus.WORKING or BookingDetailStatus.COMPLETED or BookingDetailStatus.INTERRUPTED))
                return BookingContractResult<BookingSessionDetail>.Conflict("Trạng thái đồng bộ không hợp lệ.");

            // Kiểm tra quy tắc chuyển trạng thái của chi tiết.
            if (detail.Status == status)
                return BookingContractResult<BookingSessionDetail>.Success(ToSessionDetail(detail));
            if (booking.Status != BookingStatus.CONFIRMED || !detail.CanSyncTo(status))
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

    // Dùng giao dịch PostgreSQL của module gọi để khóa lịch hẹn trước khi xử lý.
    private static Task<BookingContractResult<T>> WithLockedBookingAsync<T>(
        long bookingId, DbTransaction transaction,
        Func<BookingEntity, IBookingRepository, CancellationToken, Task<BookingContractResult<T>>> action,
        CancellationToken ct)
        => WithLockedBookingAsync(_ => Task.FromResult<long?>(bookingId), transaction, action, ct);

    // Xác định mã lịch trong cùng giao dịch rồi khóa lịch hẹn trước khi xử lý.
    private static async Task<BookingContractResult<T>> WithLockedBookingAsync<T>(
        Func<BookingDbContext, Task<long?>> findBookingId, DbTransaction transaction,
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
        if (await findBookingId(db) is not { } bookingId)
            return BookingContractResult<T>.NotFound();
        var booking = await repository.GetForUpdateAsync(bookingId, ct);
        return booking is null ? BookingContractResult<T>.NotFound() : await action(booking, repository, ct);
    }

    // Kiểm tra lịch đã xác nhận, chưa bàn giao và chỉ có chi tiết chờ thực hiện hoặc đã hủy.
    private static bool CanStartHandoff(BookingEntity booking)
        => booking.Status == BookingStatus.CONFIRMED && booking.SessionsCreatedAt is null
            && booking.BookingDetails.Any(d => d.Status == BookingDetailStatus.ASSIGNED)
            && booking.BookingDetails.All(d => d.Status is BookingDetailStatus.ASSIGNED or BookingDetailStatus.CANCELLED);

    // Lấy các chi tiết đã bàn giao, hoặc các chi tiết còn chờ nếu chưa bàn giao.
    private static IEnumerable<BookingDetail> SelectHandoffDetails(BookingEntity booking)
        => booking.SessionsCreatedAt is not null
            ? booking.BookingDetails.Where(d => d.HandedOffAt is not null)
            : booking.BookingDetails.Where(d => d.Status == BookingDetailStatus.ASSIGNED);

    // Chuyển chi tiết lịch hẹn sang dữ liệu đồng bộ phiên.
    private static BookingSessionDetail ToSessionDetail(BookingDetail detail)
        => new(detail.Id, detail.ServiceOptionsId, detail.Status);

    // Đóng gói thông tin bàn giao và danh sách mã chi tiết đã bàn giao.
    private static BookingHandoff ToHandoff(BookingEntity booking)
        => new(booking.Id, booking.SessionsCreatedAt!.Value, booking.HandedOffDetailIds());

    // Kiểm tra điều kiện tính tiền và xuất các dòng dịch vụ đã hoàn tất.
    internal static BookingContractResult<BillableBooking> GetBillableResult(BookingEntity booking)
    {
        if (booking.Status != BookingStatus.COMPLETED || !booking.HasCompleteHandoff())
            return BookingContractResult<BillableBooking>.Conflict("Lịch chưa chốt đủ các dòng đã bàn giao.");

        var details = booking.BookingDetails.Where(d => d.Status == BookingDetailStatus.COMPLETED)
            .OrderBy(d => d.Id).Select(d => new BillableBookingDetail(d.Id, d.ServiceOptionsId, d.UnitPrice)).ToArray();
        if (booking.BookingDetails.Any(d => !d.IsFinished()))
            return BookingContractResult<BillableBooking>.Conflict("Lịch không có đủ kết quả dịch vụ để lập hóa đơn.");
        return details.Length == 0
            ? BookingContractResult<BillableBooking>.Conflict("Lịch không có dịch vụ hoàn thành (mọi dòng dừng vì sự cố hoặc đã hủy) nên không lập hóa đơn.")
            : BookingContractResult<BillableBooking>.Success(new(booking.Id, booking.CustomerId, booking.Status, details));
    }
}
