using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.UnitTests;

// Tập dòng bàn giao phải đúng và đủ các dòng còn hiệu lực (BR-OPS-04, BR-BOOK-05).
public sealed class BookingHandoffTests
{
    private static Booking NewBooking() => new()
    {
        SessionsCreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        BookingDetails =
        [
            new BookingDetail { Id = 21 },
            new BookingDetail { Id = 22, Status = BookingDetailStatus.CANCELLED },
            new BookingDetail { Id = 23 }
        ]
    };

    [Fact]
    public void Rejects_a_missing_handoff_marker()
    {
        var booking = NewBooking();
        booking.SessionsCreatedAt = null;
        booking.HandedOffDetailIds = [21, 23];

        Assert.False(booking.HasCompleteHandoff());
    }

    [Theory]
    [InlineData(new long[] { 21 })]          // thiếu một dòng còn hiệu lực
    [InlineData(new long[] { 21, 23, 99 })]  // có dòng của booking khác
    [InlineData(new long[] { 21, 23, 23 })]  // trùng dòng
    public void Rejects_incomplete_foreign_or_duplicate_details(long[] handedOff)
    {
        var booking = NewBooking();
        booking.HandedOffDetailIds = handedOff;

        Assert.False(booking.HasCompleteHandoff());
    }

    [Fact]
    public void Accepts_all_active_details_in_any_order_with_cancelled_detail_omitted()
    {
        var booking = NewBooking();
        booking.HandedOffDetailIds = [23, 21];

        Assert.True(booking.HasCompleteHandoff());
    }

    [Fact]
    public void Rejects_a_legacy_handoff_awaiting_review()
    {
        var booking = NewBooking();
        booking.HandedOffDetailIds = [23, 21];
        booking.LegacyHandoffNeedsReview = true;

        Assert.False(booking.HasCompleteHandoff());
    }
}
