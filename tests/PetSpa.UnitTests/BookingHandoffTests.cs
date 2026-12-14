using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.UnitTests;

// Tập dòng bàn giao phải đúng và đủ các dòng còn hiệu lực (BR-OPS-04, BR-BOOK-05).
public sealed class BookingHandoffTests
{
    private static readonly DateTime HandoffAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // Lịch có hai dòng còn hiệu lực (21, 23) và một dòng đã hủy (22); handedOff là các dòng đã bàn giao.
    private static Booking NewBooking(params long[] handedOff) => new()
    {
        SessionsCreatedAt = HandoffAt,
        BookingDetails =
        [
            new BookingDetail { Id = 21, HandedOffAt = handedOff.Contains(21) ? HandoffAt : null },
            new BookingDetail { Id = 22, Status = BookingDetailStatus.CANCELLED, HandedOffAt = handedOff.Contains(22) ? HandoffAt : null },
            new BookingDetail { Id = 23, HandedOffAt = handedOff.Contains(23) ? HandoffAt : null }
        ]
    };

    [Fact]
    public void Rejects_a_missing_handoff_marker()
    {
        var booking = NewBooking(21, 23);
        booking.SessionsCreatedAt = null;

        Assert.False(booking.HasCompleteHandoff());
    }

    [Theory]
    [InlineData(new long[] { })]    // chưa bàn giao dòng nào
    [InlineData(new long[] { 21 })] // thiếu một dòng còn hiệu lực
    public void Rejects_an_incomplete_handoff(long[] handedOff)
        => Assert.False(NewBooking(handedOff).HasCompleteHandoff());

    [Fact]
    public void Accepts_all_active_details_with_cancelled_detail_omitted()
    {
        var booking = NewBooking(23, 21);

        Assert.True(booking.HasCompleteHandoff());
        Assert.Equal([21L, 23L], booking.HandedOffDetailIds());
    }

    // D-24: dòng dừng vì sự cố đã kết thúc nên không chặn chốt lịch; dòng đang chờ hoặc đang làm thì chặn.
    [Theory]
    [InlineData(BookingDetailStatus.ASSIGNED, false)]
    [InlineData(BookingDetailStatus.WORKING, false)]
    [InlineData(BookingDetailStatus.COMPLETED, true)]
    [InlineData(BookingDetailStatus.CANCELLED, true)]
    [InlineData(BookingDetailStatus.INTERRUPTED, true)]
    public void Interrupted_detail_counts_as_finished(BookingDetailStatus status, bool expected)
        => Assert.Equal(expected, new BookingDetail { Status = status }.IsFinished());

    // Dữ liệu cũ trước D-24: mọi dòng đã bàn giao bị hủy theo phiên vẫn là tập bàn giao đủ để quầy chốt lịch.
    [Fact]
    public void Accepts_a_legacy_handoff_whose_lines_were_all_cancelled()
    {
        var booking = NewBooking(21, 23);
        foreach (var detail in booking.BookingDetails)
            detail.Status = BookingDetailStatus.CANCELLED;

        Assert.True(booking.HasCompleteHandoff());
        Assert.All(booking.BookingDetails, detail => Assert.True(detail.IsFinished()));
    }

    // Tiến độ phiên đồng bộ vào dòng dịch vụ chỉ đi tới (BR-OPS, D-24).
    [Theory]
    [InlineData(BookingDetailStatus.ASSIGNED, BookingDetailStatus.WORKING, true)]
    [InlineData(BookingDetailStatus.ASSIGNED, BookingDetailStatus.COMPLETED, true)]
    [InlineData(BookingDetailStatus.ASSIGNED, BookingDetailStatus.INTERRUPTED, true)]
    [InlineData(BookingDetailStatus.WORKING, BookingDetailStatus.COMPLETED, true)]
    [InlineData(BookingDetailStatus.WORKING, BookingDetailStatus.INTERRUPTED, true)]
    [InlineData(BookingDetailStatus.WORKING, BookingDetailStatus.ASSIGNED, false)]
    [InlineData(BookingDetailStatus.COMPLETED, BookingDetailStatus.INTERRUPTED, false)]
    [InlineData(BookingDetailStatus.COMPLETED, BookingDetailStatus.WORKING, false)]
    [InlineData(BookingDetailStatus.INTERRUPTED, BookingDetailStatus.WORKING, false)]
    [InlineData(BookingDetailStatus.INTERRUPTED, BookingDetailStatus.COMPLETED, false)]
    [InlineData(BookingDetailStatus.CANCELLED, BookingDetailStatus.WORKING, false)]
    [InlineData(BookingDetailStatus.CANCELLED, BookingDetailStatus.INTERRUPTED, false)]
    [InlineData(BookingDetailStatus.ASSIGNED, BookingDetailStatus.CANCELLED, false)]
    public void Session_progress_only_moves_forward(BookingDetailStatus from, BookingDetailStatus to, bool expected)
        => Assert.Equal(expected, new BookingDetail { Status = from }.CanSyncTo(to));
}
