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

        // 1. Đọc mã tùy chọn và mã thú cưng của từng dòng dịch vụ.
        var rows = await readDb.BookingDetails.AsNoTracking()
            .Where(detail => bookingDetailIds.Contains(detail.Id))
            .Select(detail => new { detail.Id, detail.ServiceOptionsId, detail.Booking.PetId })
            .OrderBy(detail => detail.Id)
            .ToListAsync(ct);

        // 2. Hỏi module Customer thông tin thú cưng, module Resource tên dịch vụ (mỗi module một lần).
        var petIds = rows.Select(r => r.PetId).Distinct().ToArray();
        var petList = await customers.GetPetCareInfosAsync(petIds, ct);
        var pets = petList.ToDictionary(pet => pet.PetId);

        var optionIds = rows.Select(r => r.ServiceOptionsId).Distinct().ToArray();
        var serviceList = await resources.GetServiceOptionDescriptionsAsync(optionIds, ct);
        var services = serviceList.ToDictionary(service => service.Id);

        // 3. Ghép lại; dòng thiếu thú cưng hoặc dịch vụ thì bỏ qua.
        var result = new List<BookingDetailCareContext>();
        foreach (var row in rows)
        {
            if (!pets.TryGetValue(row.PetId, out var pet) || !services.TryGetValue(row.ServiceOptionsId, out var service))
                continue;

            result.Add(new BookingDetailCareContext(
                row.Id, pet.Name, pet.Species, pet.WeightKg, service.ServiceName, pet.SpecialNote));
        }
        return result;
    }

    // Ánh xạ mỗi mã dòng dịch vụ sang nhóm bàn giao của lịch chứa nó để vận hành theo dõi (D-25).
    // Operation chỉ hỏi các dòng còn trong hàng chờ của mình nên số lịch đọc ra luôn nhỏ.
    public async Task<IReadOnlyDictionary<long, BookingSessionGroup>> GetSessionGroupsByDetailIdsAsync(
        IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct)
    {
        var result = new Dictionary<long, BookingSessionGroup>();
        if (bookingDetailIds.Count == 0)
            return result;

        // 1. Đọc các lịch hẹn có chứa ít nhất một dòng được hỏi, kèm mọi dòng của lịch.
        var ids = bookingDetailIds.ToArray();
        var bookings = await readDb.Set<BookingEntity>().AsNoTracking()
            .Where(booking => booking.BookingDetails.Any(detail => ids.Contains(detail.Id)))
            .Include(booking => booking.BookingDetails)
            .ToListAsync(ct);

        // 2. Với mỗi lịch, tạo một nhóm rồi gắn nhóm đó cho từng dòng được hỏi.
        var requested = ids.ToHashSet();
        foreach (var booking in bookings)
        {
            long[] handedOffIds = booking.HasCompleteHandoff() ? booking.HandedOffDetailIds() : [];
            var group = new BookingSessionGroup(booking.Id, booking.Status, booking.SessionsCreatedAt, handedOffIds);

            foreach (var detail in booking.BookingDetails)
            {
                if (requested.Contains(detail.Id))
                    result.Add(detail.Id, group);
            }
        }
        return result;
    }

    // Đọc lịch và xác định các chi tiết có thể bàn giao hoặc đã bàn giao.
    public Task<BookingContractResult<BookingHandoffCandidate>> GetHandoffCandidateAsync(
        long bookingId, DbTransaction transaction, CancellationToken ct = default)
        => WithBookingAsync(bookingId, transaction, (booking, _, _) =>
        {
            // Lịch phải sẵn sàng bàn giao, hoặc đã bàn giao xong (để yêu cầu gửi lại nhận kết quả cũ).
            if (!CanStartHandoff(booking) && !booking.HasCompleteHandoff())
                return Task.FromResult(BookingContractResult<BookingHandoffCandidate>.Conflict("Lịch chưa đủ điều kiện bàn giao."));

            var details = SelectHandoffDetails(booking).OrderBy(detail => detail.Id).Select(ToSessionDetail).ToArray();
            var candidate = new BookingHandoffCandidate(
                booking.Id, booking.PetId, booking.BookingTime, details, booking.SessionsCreatedAt);
            return Task.FromResult(BookingContractResult<BookingHandoffCandidate>.Success(candidate));
        }, ct);

    // Ghi mốc đã tạo phiên và tập chi tiết bàn giao trong giao dịch của module gọi.
    public Task<BookingContractResult<BookingHandoff>> MarkSessionsCreatedAsync(
        long bookingId, IReadOnlyCollection<long> bookingDetailIds, DbTransaction transaction, CancellationToken ct = default)
        => WithBookingAsync(bookingId, transaction, async (booking, repository, token) =>
        {
            // 1. Danh sách bàn giao phải có phần tử, không trùng và có mã hợp lệ.
            var selected = bookingDetailIds.ToHashSet();
            if (selected.Count == 0 || selected.Count != bookingDetailIds.Count || selected.Any(id => id <= 0))
                return BookingContractResult<BookingHandoff>.Conflict("Tập dòng bàn giao phải có ID hợp lệ và không trùng.");

            // 2. Lịch đã bàn giao rồi (yêu cầu gửi lại): chỉ thành công nếu đúng tập dòng cũ.
            if (booking.SessionsCreatedAt.HasValue)
            {
                if (booking.HasCompleteHandoff() && selected.SetEquals(booking.HandedOffDetailIds()))
                    return BookingContractResult<BookingHandoff>.Success(ToHandoff(booking));
                return BookingContractResult<BookingHandoff>.Conflict("Lịch đã bàn giao với tập dòng khác hoặc thiếu dữ liệu.");
            }

            // 3. Lịch phải đủ điều kiện và tập dòng phải đúng bằng các dòng còn hiệu lực của lịch.
            var expectedIds = SelectHandoffDetails(booking).Select(d => d.Id);
            if (!CanStartHandoff(booking) || !selected.SetEquals(expectedIds))
                return BookingContractResult<BookingHandoff>.Conflict("Bàn giao yêu cầu lịch CONFIRMED và đủ tập dòng còn hiệu lực.");

            // 4. Ghi thời điểm bàn giao cho lịch và từng dòng được bàn giao rồi lưu.
            var now = BookingEntity.UtcNow();
            booking.SessionsCreatedAt = now;
            foreach (var detail in booking.BookingDetails)
            {
                if (selected.Contains(detail.Id))
                    detail.HandedOffAt = now;
            }
            booking.UpdatedAt = now;
            await repository.SaveChangesAsync(token);
            return BookingContractResult<BookingHandoff>.Success(ToHandoff(booking));
        }, ct);

    // Đồng bộ tiến độ của phiên vào chi tiết lịch hẹn đã bàn giao; lịch được xác định từ chi tiết.
    public Task<BookingContractResult<BookingSessionDetail>> SyncDetailStatusAsync(
        long bookingDetailId, BookingDetailStatus status, DbTransaction transaction,
        CancellationToken ct = default)
    {
        // Tìm mã lịch hẹn chứa dòng dịch vụ này (chạy trong cùng giao dịch).
        Task<long?> FindBookingIdAsync(BookingDbContext db) => db.BookingDetails
            .Where(d => d.Id == bookingDetailId)
            .Select(d => (long?)d.BookingId)
            .SingleOrDefaultAsync(ct);

        return WithBookingAsync(FindBookingIdAsync, transaction, async (booking, repository, token) =>
        {
            // 1. Dòng phải thuộc tập đã bàn giao của lịch.
            var detail = booking.BookingDetails.SingleOrDefault(d => d.Id == bookingDetailId);
            if (!booking.HasCompleteHandoff() || detail is null || detail.HandedOffAt is null)
                return BookingContractResult<BookingSessionDetail>.Conflict("Dòng dịch vụ không thuộc tập đã bàn giao của lịch.");

            // 2. Chỉ nhận ba trạng thái do phiên dịch vụ gửi sang.
            var supported = status == BookingDetailStatus.WORKING
                || status == BookingDetailStatus.COMPLETED
                || status == BookingDetailStatus.INTERRUPTED;
            if (!supported)
                return BookingContractResult<BookingSessionDetail>.Conflict("Trạng thái đồng bộ không hợp lệ.");

            // 3. Đã ở đúng trạng thái thì trả kết quả luôn (gọi lại vẫn an toàn).
            if (detail.Status == status)
                return BookingContractResult<BookingSessionDetail>.Success(ToSessionDetail(detail));

            // 4. Kiểm tra quy tắc chuyển trạng thái của dòng.
            if (booking.Status != BookingStatus.CONFIRMED || !detail.CanSyncTo(status))
                return BookingContractResult<BookingSessionDetail>.Conflict("Dòng dịch vụ không thể chuyển sang trạng thái yêu cầu.");

            // 5. Lưu tiến độ mới của dòng và cập nhật thời điểm sửa lịch.
            detail.Status = status;
            booking.UpdatedAt = BookingEntity.UtcNow();
            await repository.SaveChangesAsync(token);
            return BookingContractResult<BookingSessionDetail>.Success(ToSessionDetail(detail));
        }, ct);
    }

    // Đọc lịch hẹn và trả các chi tiết đủ điều kiện tính tiền.
    public async Task<BookingContractResult<BillableBooking>> GetBillableBookingAsync(
        long bookingId, CancellationToken ct = default)
    {
        var booking = await reader.GetByIdAsync(bookingId, ct);
        if (booking is null)
            return BookingContractResult<BillableBooking>.NotFound();
        return GetBillableResult(booking);
    }

    // Chạy thao tác trên lịch hẹn đã biết mã, trong cùng giao dịch PostgreSQL của module gọi.
    private static Task<BookingContractResult<T>> WithBookingAsync<T>(
        long bookingId, DbTransaction transaction,
        Func<BookingEntity, IBookingRepository, CancellationToken, Task<BookingContractResult<T>>> action,
        CancellationToken ct)
        => WithBookingAsync(_ => Task.FromResult<long?>(bookingId), transaction, action, ct);

    // Mở BookingDbContext dùng chung giao dịch của module gọi, tìm và tải lịch hẹn, rồi chạy `action` trên lịch đó.
    // Nhờ dùng chung giao dịch, nếu module gọi quay lui thì thay đổi ở Booking cũng quay lui theo.
    private static async Task<BookingContractResult<T>> WithBookingAsync<T>(
        Func<BookingDbContext, Task<long?>> findBookingId, DbTransaction transaction,
        Func<BookingEntity, IBookingRepository, CancellationToken, Task<BookingContractResult<T>>> action,
        CancellationToken ct)
    {
        // 1. Giao dịch phải là giao dịch Npgsql đang mở trên một kết nối.
        if (transaction is not NpgsqlTransaction { Connection: NpgsqlConnection connection })
            throw new ArgumentException("An active PostgreSQL transaction is required.", nameof(transaction));

        // 2. Tạo DbContext trên cùng kết nối và tham gia giao dịch đó.
        var options = new DbContextOptionsBuilder<BookingDbContext>().UseNpgsql(connection).Options;
        await using var db = new BookingDbContext(options);
        await using var enlisted = await db.Database.UseTransactionAsync(transaction, ct);

        // 3. Tìm mã lịch rồi khóa và tải lịch hẹn; khóa được giữ đến khi module gọi kết thúc giao dịch.
        var repository = new BookingRepository(db);
        var bookingId = await findBookingId(db);
        if (bookingId is null)
            return BookingContractResult<T>.NotFound();

        var booking = await repository.GetForUpdateAsync(bookingId.Value, ct);
        if (booking is null)
            return BookingContractResult<T>.NotFound();

        // 4. Chạy thao tác nghiệp vụ.
        return await action(booking, repository, ct);
    }

    // Lịch bắt đầu bàn giao được khi: đã CONFIRMED, chưa bàn giao, có ít nhất một dòng chờ thực hiện (ASSIGNED)
    // và các dòng còn lại đều đã hủy.
    private static bool CanStartHandoff(BookingEntity booking)
    {
        if (booking.Status != BookingStatus.CONFIRMED || booking.SessionsCreatedAt is not null)
            return false;

        var hasAssigned = booking.BookingDetails.Any(d => d.Status == BookingDetailStatus.ASSIGNED);
        var onlyAssignedOrCancelled = booking.BookingDetails.All(d =>
            d.Status == BookingDetailStatus.ASSIGNED || d.Status == BookingDetailStatus.CANCELLED);
        return hasAssigned && onlyAssignedOrCancelled;
    }

    // Lấy các chi tiết đã bàn giao, hoặc các chi tiết còn chờ nếu chưa bàn giao.
    private static IEnumerable<BookingDetail> SelectHandoffDetails(BookingEntity booking)
    {
        if (booking.SessionsCreatedAt is not null)
            return booking.BookingDetails.Where(d => d.HandedOffAt is not null);
        return booking.BookingDetails.Where(d => d.Status == BookingDetailStatus.ASSIGNED);
    }

    // Chuyển chi tiết lịch hẹn sang dữ liệu đồng bộ phiên.
    private static BookingSessionDetail ToSessionDetail(BookingDetail detail)
        => new(detail.Id, detail.ServiceOptionsId, detail.Status);

    // Đóng gói thông tin bàn giao và danh sách mã chi tiết đã bàn giao.
    private static BookingHandoff ToHandoff(BookingEntity booking)
        => new(booking.Id, booking.SessionsCreatedAt!.Value, booking.HandedOffDetailIds());

    // Kiểm tra điều kiện tính tiền và xuất các dòng dịch vụ đã hoàn tất.
    internal static BookingContractResult<BillableBooking> GetBillableResult(BookingEntity booking)
    {
        // 1. Lịch phải đã chốt (COMPLETED) và đã bàn giao đủ dòng.
        if (booking.Status != BookingStatus.COMPLETED || !booking.HasCompleteHandoff())
            return BookingContractResult<BillableBooking>.Conflict("Lịch chưa chốt đủ các dòng đã bàn giao.");

        // 2. Mọi dòng phải đã có kết quả (hoàn tất, dừng vì sự cố hoặc đã hủy).
        if (booking.BookingDetails.Any(d => !d.IsFinished()))
            return BookingContractResult<BillableBooking>.Conflict("Lịch không có đủ kết quả dịch vụ để lập hóa đơn.");

        // 3. Chỉ tính tiền các dòng hoàn tất; không có dòng nào thì không lập hóa đơn (D-24).
        var details = booking.BookingDetails
            .Where(d => d.Status == BookingDetailStatus.COMPLETED)
            .OrderBy(d => d.Id)
            .Select(d => new BillableBookingDetail(d.Id, d.ServiceOptionsId, d.UnitPrice))
            .ToArray();
        if (details.Length == 0)
            return BookingContractResult<BillableBooking>.Conflict("Lịch không có dịch vụ hoàn thành (mọi dòng dừng vì sự cố hoặc đã hủy) nên không lập hóa đơn.");

        return BookingContractResult<BillableBooking>.Success(new(booking.Id, booking.CustomerId, booking.Status, details));
    }
}
