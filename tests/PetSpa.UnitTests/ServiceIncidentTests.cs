using System.Data.Common;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Operation.Application;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.UnitTests;

// Báo sự cố dừng phiên (OPS-13 mới, D-24): quyền, lý do, trạng thái và giao dịch chung với Booking.
public sealed class ServiceIncidentTests
{
    private const long SessionId = 31;
    private const long DetailId = 41;
    private const long AssignedStaffId = 4;
    private const long AccountId = 77;
    private static readonly CancellationToken None = CancellationToken.None;

    private static ClaimsPrincipal StaffAccount(string role, long staffId) => new(new ClaimsIdentity(
        [
            new Claim(AuthClaimTypes.Subject, $"staff:{staffId}"),
            new Claim(AuthClaimTypes.Role, role),
            new Claim(AuthClaimTypes.AccountType, AccountTypes.Staff),
            new Claim(AuthClaimTypes.StaffId, staffId.ToString()),
            new Claim(AuthClaimTypes.AccountId, AccountId.ToString())
        ], "test", AuthClaimTypes.Subject, AuthClaimTypes.Role));

    private static ClaimsPrincipal Customer() => new(new ClaimsIdentity(
        [
            new Claim(AuthClaimTypes.Subject, "customer:5"),
            new Claim(AuthClaimTypes.Role, AccountRoles.Customer),
            new Claim(AuthClaimTypes.AccountType, AccountTypes.Customer),
            new Claim(AuthClaimTypes.CustomerId, "5")
        ], "test", AuthClaimTypes.Subject, AuthClaimTypes.Role));

    private static ServiceSession Session(ServiceSessionStatus status, DateTime? revokedAt = null) => new()
    {
        Id = SessionId,
        BookingDetailId = DetailId,
        RoomId = 2,
        Room = new Room { Id = 2, RoomName = "Bath", RoomType = "Bath", Status = RoomStatus.AVAILABLE },
        Status = status,
        StaffAssignments =
        [
            new StaffAssignment { Id = 51, ServiceSessionId = SessionId, StaffId = AssignedStaffId, RevokedAt = revokedAt }
        ]
    };

    private static (ServiceSessionService Service, FakeSessions Sessions, FakeBooking Booking) Arrange(
        ServiceSession? session, BookingContractStatus bookingAnswer = BookingContractStatus.Success)
    {
        var sessions = new FakeSessions(session);
        var booking = new FakeBooking(bookingAnswer);
        return (new ServiceSessionService(sessions, booking), sessions, booking);
    }

    [Fact]
    public async Task Customer_cannot_report_an_incident()
    {
        var (service, sessions, _) = Arrange(Session(ServiceSessionStatus.WAITING));

        var result = await service.ReportIncidentAsync(SessionId, new("Pet is sick"), Customer(), None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        Assert.Equal(0, sessions.TransactionsStarted);
    }

    // Lý do bắt buộc, được cắt khoảng trắng và tối đa 500 ký tự (khớp cột incident_reason).
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Rejects_a_missing_or_blank_reason(string? reason)
    {
        var (service, sessions, _) = Arrange(Session(ServiceSessionStatus.WAITING));

        var result = await service.ReportIncidentAsync(SessionId, new(reason),
            StaffAccount(AccountRoles.Receptionist, 3), None);

        Assert.Equal(ResultStatus.BadRequest, result.Status);
        Assert.Equal(["reason"], result.Errors!.Keys);
        Assert.Equal(0, sessions.TransactionsStarted);
    }

    [Fact]
    public async Task Rejects_a_missing_body_and_an_invalid_id()
    {
        var (service, _, _) = Arrange(Session(ServiceSessionStatus.WAITING));
        var desk = StaffAccount(AccountRoles.Receptionist, 3);

        Assert.Equal(["reason"], (await service.ReportIncidentAsync(SessionId, null, desk, None)).Errors!.Keys);
        Assert.Equal(["id"], (await service.ReportIncidentAsync(0, new("Pet is sick"), desk, None)).Errors!.Keys);
    }

    [Fact]
    public async Task Accepts_exactly_500_characters_after_trimming_and_rejects_501()
    {
        var desk = StaffAccount(AccountRoles.Receptionist, 3);
        var (service, _, _) = Arrange(Session(ServiceSessionStatus.WAITING));

        var tooLong = await service.ReportIncidentAsync(SessionId, new(new string('x', 501)), desk, None);
        var fits = await service.ReportIncidentAsync(SessionId, new("  " + new string('x', 500) + "  "), desk, None);

        Assert.Equal(ResultStatus.BadRequest, tooLong.Status);
        Assert.Equal(ResultStatus.Success, fits.Status);
        Assert.Equal(500, fits.Value!.Incident!.Reason.Length);
    }

    [Fact]
    public async Task Unknown_session_is_not_found()
    {
        var (service, _, booking) = Arrange(session: null);

        var result = await service.ReportIncidentAsync(SessionId, new("Pet is sick"),
            StaffAccount(AccountRoles.Manager, 2), None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Empty(booking.Calls);
    }

    // Nhân viên chỉ báo được phiên mình đang được giao; admin không vận hành phiên (D-22).
    [Theory]
    [InlineData(AccountRoles.Staff, 9L, false)]
    [InlineData(AccountRoles.Staff, AssignedStaffId, true)]
    [InlineData(AccountRoles.Admin, 1L, false)]
    public async Task Employees_other_than_the_assignee_are_forbidden(string role, long staffId, bool revoked)
    {
        var session = Session(ServiceSessionStatus.WAITING, revoked ? DateTime.UtcNow : null);
        var (service, sessions, booking) = Arrange(session);

        var result = await service.ReportIncidentAsync(SessionId, new("Pet is sick"), StaffAccount(role, staffId), None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        Assert.Equal(ServiceSessionStatus.WAITING, session.Status);
        Assert.Empty(booking.Calls);
        Assert.False(sessions.Committed);
    }

    [Theory]
    [InlineData(AccountRoles.Receptionist, 3L, ServiceSessionStatus.WAITING)]
    [InlineData(AccountRoles.Manager, 2L, ServiceSessionStatus.IN_PROGRESS)]
    [InlineData(AccountRoles.Staff, AssignedStaffId, ServiceSessionStatus.IN_PROGRESS)]
    public async Task Front_desk_or_assignee_stops_the_session_and_its_booking_line_together(
        string role, long staffId, ServiceSessionStatus from)
    {
        var session = Session(from);
        var (service, sessions, booking) = Arrange(session);

        var result = await service.ReportIncidentAsync(SessionId, new("  The pet is too stressed.  "),
            StaffAccount(role, staffId), None);

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(ServiceSessionStatus.INTERRUPTED, session.Status);
        Assert.Equal("The pet is too stressed.", session.IncidentReason);
        Assert.Equal(AccountId, session.InterruptedByAccountId);
        Assert.NotNull(session.InterruptedAt);
        Assert.Equal(0, session.InterruptedAt!.Value.Ticks % 10);
        Assert.Null(session.FinishedAt);
        Assert.Equal(new[] { (DetailId, BookingDetailStatus.INTERRUPTED) }, booking.Calls);
        Assert.True(sessions.Committed);
        // Phân công được giữ làm lịch sử ai đã nhận việc.
        Assert.Null(session.StaffAssignments.Single().RevokedAt);
        Assert.Equal(new SessionIncidentResponse("The pet is too stressed.", session.InterruptedAt.Value, AccountId),
            result.Value!.Incident);
    }

    [Theory]
    [InlineData(BookingContractStatus.Conflict)]
    [InlineData(BookingContractStatus.NotFound)]
    public async Task Booking_refusal_does_not_commit_the_incident(BookingContractStatus answer)
    {
        var (service, sessions, _) = Arrange(Session(ServiceSessionStatus.WAITING), answer);

        var result = await service.ReportIncidentAsync(SessionId, new("Pet is sick"),
            StaffAccount(AccountRoles.Receptionist, 3), None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.False(sessions.Committed);
    }

    [Fact]
    public async Task Reporting_again_keeps_the_first_report_without_writing()
    {
        var firstAt = new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc);
        var session = Session(ServiceSessionStatus.INTERRUPTED);
        session.IncidentReason = "First reason";
        session.InterruptedAt = firstAt;
        session.InterruptedByAccountId = 12;
        var (service, sessions, booking) = Arrange(session);

        var result = await service.ReportIncidentAsync(SessionId, new("Second reason"),
            StaffAccount(AccountRoles.Staff, AssignedStaffId), None);

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(new SessionIncidentResponse("First reason", firstAt, 12), result.Value!.Incident);
        Assert.Equal(0, sessions.Saves);
        Assert.Empty(booking.Calls);
        Assert.False(sessions.Committed);
    }

    // Phiên đã hoàn tất và phiên CANCELLED của dữ liệu cũ đã kết thúc, không dừng được nữa.
    [Theory]
    [InlineData(ServiceSessionStatus.COMPLETED)]
    [InlineData(ServiceSessionStatus.CANCELLED)]
    public async Task Finished_sessions_cannot_be_interrupted(ServiceSessionStatus status)
    {
        var session = Session(status);
        var (service, sessions, booking) = Arrange(session);

        var result = await service.ReportIncidentAsync(SessionId, new("Pet is sick"),
            StaffAccount(AccountRoles.Manager, 2), None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal(status, session.Status);
        Assert.Empty(booking.Calls);
        Assert.False(sessions.Committed);
    }

    // Phiên đã dừng vì sự cố không được bắt đầu lại hay hoàn tất qua PATCH status.
    [Theory]
    [InlineData(ServiceSessionStatus.IN_PROGRESS)]
    [InlineData(ServiceSessionStatus.COMPLETED)]
    public async Task Interrupted_session_cannot_be_started_or_completed(ServiceSessionStatus target)
    {
        var session = Session(ServiceSessionStatus.INTERRUPTED);
        session.IncidentReason = "Pet is sick";
        session.InterruptedAt = DateTime.UtcNow;
        var (service, sessions, booking) = Arrange(session);

        var result = await service.PatchAsync(SessionId, new UpdateServiceSessionRequest(Status: target),
            StaffAccount(AccountRoles.Staff, AssignedStaffId), None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal(ServiceSessionStatus.INTERRUPTED, session.Status);
        Assert.Empty(booking.Calls);
        Assert.False(sessions.Committed);
    }

    // PATCH status không còn là đường dừng phiên; sự cố dùng POST /incident.
    [Theory]
    [InlineData(ServiceSessionStatus.INTERRUPTED)]
    [InlineData(ServiceSessionStatus.CANCELLED)]
    public async Task Patch_cannot_set_a_stopped_status(ServiceSessionStatus target)
    {
        var (service, sessions, _) = Arrange(Session(ServiceSessionStatus.WAITING));

        var result = await service.PatchAsync(SessionId, new UpdateServiceSessionRequest(Status: target),
            StaffAccount(AccountRoles.Staff, AssignedStaffId), None);

        Assert.Equal(ResultStatus.BadRequest, result.Status);
        Assert.Equal(0, sessions.TransactionsStarted);
    }

    private sealed class FakeSessions(ServiceSession? session) : IServiceSessionRepository
    {
        public int TransactionsStarted { get; private set; }
        public int Saves { get; private set; }
        public bool Committed => transaction?.Committed == true;
        private FakeTransaction? transaction;

        public Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct)
        {
            TransactionsStarted++;
            transaction = new FakeTransaction();
            return Task.FromResult<IDbContextTransaction>(transaction);
        }

        public Task<ServiceSession?> GetForUpdateAsync(long id, CancellationToken ct)
            => Task.FromResult(session?.Id == id ? session : null);

        public Task SaveChangesAsync(CancellationToken ct)
        {
            Saves++;
            return Task.CompletedTask;
        }

        public Task<bool> HasRunningRoomSessionAsync(long roomId, CancellationToken ct) => Task.FromResult(false);

        public Task<List<ServiceSession>> GetByBookingDetailIdsAsync(long[] bookingDetailIds, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<bool> HasSessionsForDetailsAsync(long[] bookingDetailIds, CancellationToken ct)
            => throw new NotSupportedException();
        public Task<IReadOnlyList<OpenQueueSession>> GetOpenQueueSessionsAsync(CancellationToken ct)
            => throw new NotSupportedException();
        public Task CloseQueueAsync(IReadOnlyCollection<long> bookingDetailIds, DateTime closedAt, CancellationToken ct)
            => throw new NotSupportedException();
        public void AddRange(IReadOnlyCollection<ServiceSession> sessions) => throw new NotSupportedException();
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
    }

    // Giao dịch giả: GetDbTransaction() đọc IInfrastructure<DbTransaction>; contract giả không dùng tới kết nối.
    private sealed class FakeTransaction : IDbContextTransaction, IInfrastructure<DbTransaction>
    {
        public bool Committed { get; private set; }
        public Guid TransactionId { get; } = Guid.NewGuid();
        public DbTransaction Instance => null!;
        public void Commit() => Committed = true;
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            Committed = true;
            return Task.CompletedTask;
        }
        public void Rollback() { }
        public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeBooking(BookingContractStatus answer) : IBookingModule
    {
        public List<(long DetailId, BookingDetailStatus Status)> Calls { get; } = [];

        public Task<BookingContractResult<BookingSessionDetail>> SyncDetailStatusAsync(long bookingDetailId,
            BookingDetailStatus status, DbTransaction transaction, CancellationToken ct = default)
        {
            Calls.Add((bookingDetailId, status));
            return Task.FromResult(answer == BookingContractStatus.Success
                ? new BookingContractResult<BookingSessionDetail>(answer, new(bookingDetailId, 1, status))
                : new BookingContractResult<BookingSessionDetail>(answer, Message: "Booking refused."));
        }

        public Task<BookingContractResult<BookingHandoffCandidate>> GetHandoffCandidateAsync(long bookingId,
            DbTransaction transaction, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<BookingContractResult<BookingHandoff>> MarkSessionsCreatedAsync(long bookingId,
            IReadOnlyCollection<long> bookingDetailIds, DbTransaction transaction, CancellationToken ct = default)
            => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<long, BookingSessionGroup>> GetSessionGroupsByDetailIdsAsync(
            IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<BookingDetailCareContext>> GetDetailCareContextsAsync(
            IReadOnlyCollection<long> bookingDetailIds, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<BookingContractResult<BillableBooking>> GetBillableBookingAsync(long bookingId,
            CancellationToken ct = default) => throw new NotSupportedException();
    }
}
