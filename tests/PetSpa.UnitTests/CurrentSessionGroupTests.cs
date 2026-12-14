using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.UnitTests;

// Cờ chốt lịch và lập hóa đơn của nhóm phiên hiện tại (OPS-21, D-24).
public sealed class CurrentSessionGroupTests
{
    private static readonly DateTime HandoffAt = new(2026, 12, 1, 2, 0, 0, DateTimeKind.Utc);

    private static BookingSessionGroup Group(BookingStatus status, params long[] handedOff)
        => new(91, status, HandoffAt, handedOff);

    private static ServiceSession Session(long detailId, ServiceSessionStatus status) => new()
    {
        Id = detailId + 100,
        BookingDetailId = detailId,
        Status = status,
        IncidentReason = status == ServiceSessionStatus.INTERRUPTED ? "Pet is sick" : null,
        InterruptedAt = status == ServiceSessionStatus.INTERRUPTED ? HandoffAt.AddHours(1) : null
    };

    [Fact]
    public void Booking_with_a_completed_and_an_interrupted_session_can_be_closed_but_not_billed_yet()
    {
        var group = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.CONFIRMED, 1, 2),
            [Session(1, ServiceSessionStatus.COMPLETED), Session(2, ServiceSessionStatus.INTERRUPTED)]);

        Assert.Equal((0, 0, 1, 0, 1), (group.Waiting, group.InProgress, group.Completed, group.Cancelled, group.Interrupted));
        Assert.True(group.CanCompleteBooking);
        Assert.False(group.CanCreateInvoice);
        Assert.Equal("Pet is sick", group.Sessions.Single(s => s.BookingDetailId == 2).Incident!.Reason);
        Assert.Null(group.Sessions.Single(s => s.BookingDetailId == 1).Incident);
    }

    // D-24: lịch đã check-in không hủy được nên nhóm mà mọi phiên dừng vì sự cố vẫn được chốt.
    [Fact]
    public void Booking_whose_sessions_all_stopped_for_incidents_can_still_be_closed()
    {
        var group = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.CONFIRMED, 1, 2),
            [Session(1, ServiceSessionStatus.INTERRUPTED), Session(2, ServiceSessionStatus.INTERRUPTED)]);

        Assert.True(group.CanCompleteBooking);
        Assert.False(group.CanCreateInvoice);
    }

    // Dữ liệu cũ: phiên CANCELLED trước D-24 cũng đã kết thúc.
    [Fact]
    public void Legacy_cancelled_sessions_count_as_finished()
    {
        var group = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.CONFIRMED, 1),
            [Session(1, ServiceSessionStatus.CANCELLED)]);

        Assert.Equal(1, group.Cancelled);
        Assert.True(group.CanCompleteBooking);
    }

    [Theory]
    [InlineData(ServiceSessionStatus.WAITING)]
    [InlineData(ServiceSessionStatus.IN_PROGRESS)]
    public void Unfinished_session_blocks_closing(ServiceSessionStatus unfinished)
    {
        var group = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.CONFIRMED, 1, 2),
            [Session(1, ServiceSessionStatus.COMPLETED), Session(2, unfinished)]);

        Assert.False(group.CanCompleteBooking);
        Assert.False(group.CanCreateInvoice);
    }

    // Thiếu phiên cho một dòng đã bàn giao, hoặc lịch chưa có tập bàn giao hợp lệ, thì không chốt được.
    [Fact]
    public void Missing_session_or_handoff_blocks_closing()
    {
        var missing = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.CONFIRMED, 1, 2),
            [Session(1, ServiceSessionStatus.COMPLETED)]);
        var noHandoff = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.CONFIRMED),
            [Session(1, ServiceSessionStatus.COMPLETED)]);
        var foreign = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.CONFIRMED, 1),
            [Session(3, ServiceSessionStatus.COMPLETED)]);

        Assert.False(missing.CanCompleteBooking);
        Assert.False(noHandoff.CanCompleteBooking);
        Assert.False(foreign.CanCompleteBooking);
    }

    [Fact]
    public void Completed_booking_with_a_completed_service_waits_for_an_invoice()
    {
        var group = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.COMPLETED, 1, 2),
            [Session(1, ServiceSessionStatus.COMPLETED), Session(2, ServiceSessionStatus.INTERRUPTED)]);

        Assert.False(group.CanCompleteBooking);
        Assert.True(group.CanCreateInvoice);
    }

    [Fact]
    public void Completed_booking_without_a_completed_service_is_never_billed()
    {
        var group = ServiceSessionGroupService.ToCurrentGroup(Group(BookingStatus.COMPLETED, 1),
            [Session(1, ServiceSessionStatus.INTERRUPTED)]);

        Assert.False(group.CanCompleteBooking);
        Assert.False(group.CanCreateInvoice);
    }
}
