using System.Data.Common;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Billing.Contracts;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Operation.Application;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.UnitTests;

// Hàng chờ của quầy (OPS-21, D-25): nhóm nào hiện, nhóm nào tạm ẩn, nhóm nào rời hẳn,
// và mỗi lần hỏi chỉ đọc các nhóm còn mở dù lịch sử dài đến đâu.
public sealed class CurrentSessionQueueTests
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTime HandoffAt = new(2026, 12, 1, 2, 0, 0, DateTimeKind.Utc);

    private static ClaimsPrincipal Desk() => new(new ClaimsIdentity(
        [
            new Claim(AuthClaimTypes.Subject, "staff:3"),
            new Claim(AuthClaimTypes.Role, AccountRoles.Receptionist),
            new Claim(AuthClaimTypes.AccountType, AccountTypes.Staff),
            new Claim(AuthClaimTypes.StaffId, "3")
        ], "test", AuthClaimTypes.Subject, AuthClaimTypes.Role));

    // paid: null = chưa có hóa đơn hiệu lực, false = UNPAID, true = PAID.
    [Theory]
    [InlineData(BookingStatus.CONFIRMED, null, new[] { ServiceSessionStatus.WAITING, ServiceSessionStatus.IN_PROGRESS }, "Show")]
    [InlineData(BookingStatus.CONFIRMED, null, new[] { ServiceSessionStatus.INTERRUPTED }, "Show")]
    [InlineData(BookingStatus.COMPLETED, null, new[] { ServiceSessionStatus.COMPLETED, ServiceSessionStatus.INTERRUPTED }, "Show")]
    [InlineData(BookingStatus.COMPLETED, false, new[] { ServiceSessionStatus.COMPLETED }, "Hide")]
    [InlineData(BookingStatus.COMPLETED, true, new[] { ServiceSessionStatus.COMPLETED }, "Close")]
    [InlineData(BookingStatus.COMPLETED, null, new[] { ServiceSessionStatus.INTERRUPTED, ServiceSessionStatus.INTERRUPTED }, "Close")]
    [InlineData(BookingStatus.COMPLETED, null, new[] { ServiceSessionStatus.CANCELLED }, "Close")]
    [InlineData(BookingStatus.CANCELLED, null, new[] { ServiceSessionStatus.CANCELLED }, "Close")]
    [InlineData(BookingStatus.PENDING, null, new[] { ServiceSessionStatus.WAITING }, "Hide")]
    public void Classifies_each_group(BookingStatus status, bool? paid, ServiceSessionStatus[] sessions, string expected)
    {
        var group = new BookingSessionGroup(7, status, HandoffAt, [71]);
        var invoice = paid is { } isPaid ? new BookingInvoiceState(7, isPaid) : null;

        Assert.Equal(Enum.Parse<QueueDecision>(expected), CurrentSessionQueue.Classify(group, sessions, invoice));
    }

    [Fact]
    public async Task Shows_open_work_hides_unpaid_and_closes_finished_groups()
    {
        var queue = new Queue();
        queue.Add(1, BookingStatus.CONFIRMED, null, ServiceSessionStatus.IN_PROGRESS, ServiceSessionStatus.WAITING);
        queue.Add(2, BookingStatus.COMPLETED, null, ServiceSessionStatus.COMPLETED, ServiceSessionStatus.INTERRUPTED);
        queue.Add(3, BookingStatus.COMPLETED, false, ServiceSessionStatus.COMPLETED);
        queue.Add(4, BookingStatus.COMPLETED, true, ServiceSessionStatus.COMPLETED);
        queue.Add(5, BookingStatus.COMPLETED, null, ServiceSessionStatus.INTERRUPTED);
        queue.Add(6, BookingStatus.CANCELLED, null, ServiceSessionStatus.CANCELLED);
        queue.AddOrphanSession(999);

        var page = await queue.ReadAsync();

        Assert.Equal([1L, 2L], page.Items.Select(item => item.BookingId));
        Assert.Null(page.NextAfterBookingId);
        Assert.True(page.Items.Single(item => item.BookingId == 2).CanCreateInvoice);
        Assert.Equal([4L, 5L, 6L], queue.ClosedBookingIds());
        Assert.True(queue.IsClosed(999));
        // UNPAID chỉ bị ẩn: phiên vẫn mở để quay lại khi hóa đơn bị hủy.
        Assert.False(queue.IsClosed(31));
    }

    [Fact]
    public async Task Cancelled_unpaid_invoice_puts_the_booking_back()
    {
        var queue = new Queue();
        queue.Add(3, BookingStatus.COMPLETED, false, ServiceSessionStatus.COMPLETED);
        Assert.Empty((await queue.ReadAsync()).Items);

        queue.Billing.States.Remove(3);

        var item = Assert.Single((await queue.ReadAsync()).Items);
        Assert.Equal(3, item.BookingId);
        Assert.True(item.CanCreateInvoice);
    }

    // Lỗi hiệu năng sau D-23: lịch đã thu tiền vẫn COMPLETED nên trước đây mỗi lần hỏi quét lại cả lịch sử.
    [Fact]
    public async Task Long_history_of_closed_groups_does_not_add_work()
    {
        var queue = new Queue();
        for (long bookingId = 1_000; bookingId < 11_000; bookingId++)
            queue.Add(bookingId, BookingStatus.COMPLETED, true, ServiceSessionStatus.COMPLETED);
        queue.CloseAll();
        queue.Add(20_001, BookingStatus.CONFIRMED, null, ServiceSessionStatus.WAITING);
        queue.Add(20_002, BookingStatus.COMPLETED, null, ServiceSessionStatus.COMPLETED);

        var page = await queue.ReadAsync();

        Assert.Equal([20_001L, 20_002L], page.Items.Select(item => item.BookingId));
        Assert.Equal(1, queue.Booking.Calls);
        Assert.Equal(1, queue.Billing.Calls);
        Assert.Equal(2, queue.Booking.LastRequestedDetailCount);
        Assert.Equal(0, queue.Sessions.CloseCalls);
    }

    [Fact]
    public async Task Closed_groups_are_not_read_again()
    {
        var queue = new Queue();
        queue.Add(4, BookingStatus.COMPLETED, true, ServiceSessionStatus.COMPLETED, ServiceSessionStatus.COMPLETED);
        queue.Add(8, BookingStatus.CONFIRMED, null, ServiceSessionStatus.WAITING);

        await queue.ReadAsync();
        await queue.ReadAsync();

        Assert.Equal(1, queue.Sessions.CloseCalls);
        Assert.Equal(1, queue.Booking.LastRequestedDetailCount);
    }

    [Fact]
    public async Task Pages_follow_the_booking_cursor()
    {
        var queue = new Queue();
        foreach (var bookingId in new long[] { 5, 1, 4, 2, 3 })
            queue.Add(bookingId, BookingStatus.CONFIRMED, null, ServiceSessionStatus.WAITING);

        var first = await queue.ReadAsync(pageSize: 2);
        var second = await queue.ReadAsync(first.NextAfterBookingId, 2);
        var last = await queue.ReadAsync(second.NextAfterBookingId, 2);

        Assert.Equal([1L, 2L], first.Items.Select(item => item.BookingId));
        Assert.Equal(2L, first.NextAfterBookingId);
        Assert.Equal([3L, 4L], second.Items.Select(item => item.BookingId));
        Assert.Equal(4L, second.NextAfterBookingId);
        Assert.Equal([5L], last.Items.Select(item => item.BookingId));
        Assert.Null(last.NextAfterBookingId);
    }

    [Fact]
    public async Task Empty_queue_does_not_call_other_modules()
    {
        var queue = new Queue();

        var page = await queue.ReadAsync();

        Assert.Empty(page.Items);
        Assert.Equal((0, 0), (queue.Booking.Calls, queue.Billing.Calls));
    }

    // Dựng dữ liệu hàng chờ trong bộ nhớ: mỗi lịch có các dòng bookingId * 10 + i và một phiên cho mỗi dòng.
    private sealed class Queue
    {
        public QueueSessions Sessions { get; } = new();
        public QueueBooking Booking { get; } = new();
        public QueueBilling Billing { get; } = new();

        public void Add(long bookingId, BookingStatus status, bool? paid, params ServiceSessionStatus[] sessionStatuses)
        {
            var detailIds = sessionStatuses.Select((_, index) => bookingId * 10 + index + 1).ToArray();
            var group = new BookingSessionGroup(bookingId, status, HandoffAt, detailIds);
            foreach (var (detailId, sessionStatus) in detailIds.Zip(sessionStatuses))
            {
                Booking.Groups[detailId] = group;
                Sessions.Rows.Add(new ServiceSession
                {
                    Id = detailId,
                    BookingDetailId = detailId,
                    Status = sessionStatus,
                    IncidentReason = sessionStatus == ServiceSessionStatus.INTERRUPTED ? "Pet is sick" : null,
                    InterruptedAt = sessionStatus == ServiceSessionStatus.INTERRUPTED ? HandoffAt : null
                });
            }
            if (paid is { } isPaid)
                Billing.States[bookingId] = new BookingInvoiceState(bookingId, isPaid);
        }

        // Phiên mà Booking không còn dòng dịch vụ tương ứng.
        public void AddOrphanSession(long detailId)
            => Sessions.Rows.Add(new ServiceSession { Id = detailId, BookingDetailId = detailId, Status = ServiceSessionStatus.WAITING });

        public void CloseAll()
        {
            foreach (var row in Sessions.Rows)
                row.QueueClosedAt = HandoffAt;
        }

        public bool IsClosed(long detailId) => Sessions.Rows.Single(row => row.BookingDetailId == detailId).QueueClosedAt is not null;

        public long[] ClosedBookingIds() => Sessions.Rows
            .Where(row => row.QueueClosedAt is not null && Booking.Groups.ContainsKey(row.BookingDetailId))
            .Select(row => Booking.Groups[row.BookingDetailId].BookingId).Distinct().Order().ToArray();

        public async Task<CurrentServiceSessionPage> ReadAsync(long? afterBookingId = null, int? pageSize = null)
        {
            var result = await new ServiceSessionGroupService(Sessions, Booking, Billing)
                .GetCurrentAsync(afterBookingId, pageSize, Desk(), None);
            Assert.Equal(ResultStatus.Success, result.Status);
            return result.Value!;
        }
    }

    private sealed class QueueSessions : IServiceSessionRepository
    {
        public List<ServiceSession> Rows { get; } = [];
        public int CloseCalls { get; private set; }

        public Task<IReadOnlyList<OpenQueueSession>> GetOpenQueueSessionsAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<OpenQueueSession>>(Rows.Where(row => row.QueueClosedAt is null)
                .Select(row => new OpenQueueSession(row.BookingDetailId, row.Status)).ToList());

        public Task CloseQueueAsync(IReadOnlyCollection<long> bookingDetailIds, DateTime closedAt, CancellationToken ct)
        {
            CloseCalls++;
            foreach (var row in Rows.Where(row => bookingDetailIds.Contains(row.BookingDetailId) && row.QueueClosedAt is null))
                row.QueueClosedAt = closedAt;
            return Task.CompletedTask;
        }

        public Task<List<ServiceSession>> GetByBookingDetailIdsAsync(long[] bookingDetailIds, CancellationToken ct)
            => Task.FromResult(Rows.Where(row => bookingDetailIds.Contains(row.BookingDetailId))
                .OrderBy(row => row.BookingDetailId).ToList());

        public Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasSessionsForDetailsAsync(long[] bookingDetailIds, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasRunningRoomSessionAsync(long roomId, CancellationToken ct) => throw new NotSupportedException();
        public void AddRange(IReadOnlyCollection<ServiceSession> sessions) => throw new NotSupportedException();
        public Task<ServiceSession?> GetForUpdateAsync(long id, CancellationToken ct) => throw new NotSupportedException();
        public Task<ServiceSession?> GetByIdReadOnlyAsync(long id, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<MyServiceSessionResponse>> GetActiveAssignedSessionsByStaffIdAsync(
            long staffId, PersonalDateWindow window, CancellationToken ct) => throw new NotSupportedException();
        public Task<Room?> GetRoomForUpdateAsync(long roomId, CancellationToken ct) => throw new NotSupportedException();
        public Task LockStaffAsync(IReadOnlyCollection<long> staffIds, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasOverlappingRoomSessionAsync(long roomId, DateTime startUtc, DateTime endUtc,
            long excludeSessionId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<long>> GetStaffIdsWithCoveringShiftAsync(IReadOnlyCollection<long> staffIds,
            DateOnly shiftDate, TimeOnly startTime, TimeOnly endTime, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<long>> GetStaffIdsWithOverlappingAssignmentAsync(IReadOnlyCollection<long> staffIds,
            DateTime startUtc, DateTime endUtc, long excludeSessionId, CancellationToken ct) => throw new NotSupportedException();
        public Task SaveChangesAsync(CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class QueueBooking : IBookingModule
    {
        public Dictionary<long, BookingSessionGroup> Groups { get; } = [];
        public int Calls { get; private set; }
        public int LastRequestedDetailCount { get; private set; }

        public Task<IReadOnlyDictionary<long, BookingSessionGroup>> GetSessionGroupsByDetailIdsAsync(
            IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct)
        {
            Calls++;
            LastRequestedDetailCount = bookingDetailIds.Count;
            return Task.FromResult<IReadOnlyDictionary<long, BookingSessionGroup>>(bookingDetailIds
                .Where(Groups.ContainsKey).ToDictionary(id => id, id => Groups[id]));
        }

        public Task<BookingContractResult<BookingHandoffCandidate>> GetHandoffCandidateAsync(long bookingId,
            DbTransaction transaction, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<BookingContractResult<BookingHandoff>> MarkSessionsCreatedAsync(long bookingId,
            IReadOnlyCollection<long> bookingDetailIds, DbTransaction transaction, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<BookingContractResult<BookingSessionDetail>> SyncDetailStatusAsync(long bookingDetailId,
            BookingDetailStatus status, DbTransaction transaction, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<BookingDetailCareContext>> GetDetailCareContextsAsync(
            IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<BookingContractResult<BillableBooking>> GetBillableBookingAsync(long bookingId,
            CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class QueueBilling : IBillingModule
    {
        public Dictionary<long, BookingInvoiceState> States { get; } = [];
        public int Calls { get; private set; }

        public Task<IReadOnlyList<BookingInvoiceState>> GetActiveInvoiceStatesAsync(long[] bookingIds, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<BookingInvoiceState>>(
                bookingIds.Where(States.ContainsKey).Select(id => States[id]).ToList());
        }

        public Task<IReadOnlyList<long>> GetBookingIdsWithActiveInvoicesAsync(long[] bookingIds, CancellationToken ct)
            => throw new NotSupportedException();
    }
}
