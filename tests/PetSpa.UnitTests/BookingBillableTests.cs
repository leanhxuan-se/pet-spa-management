using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Booking.Infrastructure.Services;

namespace PetSpa.UnitTests;

// Dữ liệu tính tiền Booking cấp cho Billing (BILL-01, D-24): chỉ dịch vụ COMPLETED, theo giá đã chốt lúc đặt.
public sealed class BookingBillableTests
{
    private static readonly DateTime HandoffAt = new(2026, 12, 1, 2, 0, 0, DateTimeKind.Utc);

    private static Booking NewBooking(BookingStatus status, params (long Id, BookingDetailStatus Status, decimal Price)[] lines)
        => new()
        {
            Id = 7,
            CustomerId = 5,
            Status = status,
            SessionsCreatedAt = HandoffAt,
            BookingDetails = lines.Select(line => new BookingDetail
            {
                Id = line.Id,
                BookingId = 7,
                ServiceOptionsId = line.Id * 10,
                UnitPrice = line.Price,
                Status = line.Status,
                HandedOffAt = HandoffAt
            }).ToList()
        };

    [Fact]
    public void Bills_only_completed_services_at_the_saved_price()
    {
        var result = BookingModuleContract.GetBillableResult(NewBooking(BookingStatus.COMPLETED,
            (2, BookingDetailStatus.INTERRUPTED, 80_000m), (1, BookingDetailStatus.COMPLETED, 120_500.50m)));

        Assert.Equal(BookingContractStatus.Success, result.Status);
        Assert.Equal([new BillableBookingDetail(1, 10, 120_500.50m)], result.Value!.Details);
        Assert.Equal((7L, 5L, BookingStatus.COMPLETED), (result.Value.BookingId, result.Value.CustomerId, result.Value.Status));
    }

    // Dữ liệu cũ: dòng đã hủy sau bàn giao không tính tiền nhưng không chặn lập hóa đơn.
    [Fact]
    public void Legacy_cancelled_line_is_skipped()
    {
        var result = BookingModuleContract.GetBillableResult(NewBooking(BookingStatus.COMPLETED,
            (1, BookingDetailStatus.COMPLETED, 100m), (2, BookingDetailStatus.CANCELLED, 50m)));

        Assert.Equal(BookingContractStatus.Success, result.Status);
        Assert.Equal([1L], result.Value!.Details.Select(detail => detail.BookingDetailId));
    }

    [Theory]
    [InlineData(BookingDetailStatus.INTERRUPTED)]
    [InlineData(BookingDetailStatus.CANCELLED)]
    public void Booking_without_a_completed_service_is_not_billable(BookingDetailStatus stopped)
    {
        var result = BookingModuleContract.GetBillableResult(NewBooking(BookingStatus.COMPLETED,
            (1, stopped, 100m), (2, BookingDetailStatus.INTERRUPTED, 50m)));

        Assert.Equal(BookingContractStatus.Conflict, result.Status);
        Assert.Null(result.Value);
    }

    [Theory]
    [InlineData(BookingStatus.PENDING)]
    [InlineData(BookingStatus.CONFIRMED)]
    [InlineData(BookingStatus.CANCELLED)]
    public void Only_completed_bookings_are_billable(BookingStatus status)
        => Assert.Equal(BookingContractStatus.Conflict, BookingModuleContract.GetBillableResult(
            NewBooking(status, (1, BookingDetailStatus.COMPLETED, 100m))).Status);

    [Fact]
    public void Unfinished_or_missing_handoff_lines_block_billing()
    {
        var working = NewBooking(BookingStatus.COMPLETED,
            (1, BookingDetailStatus.COMPLETED, 100m), (2, BookingDetailStatus.WORKING, 50m));
        var notHandedOff = NewBooking(BookingStatus.COMPLETED,
            (1, BookingDetailStatus.COMPLETED, 100m), (2, BookingDetailStatus.COMPLETED, 50m));
        notHandedOff.BookingDetails.Last().HandedOffAt = null;
        var noHandoff = NewBooking(BookingStatus.COMPLETED, (1, BookingDetailStatus.COMPLETED, 100m));
        noHandoff.SessionsCreatedAt = null;

        Assert.Equal(BookingContractStatus.Conflict, BookingModuleContract.GetBillableResult(working).Status);
        Assert.Equal(BookingContractStatus.Conflict, BookingModuleContract.GetBillableResult(notHandedOff).Status);
        Assert.Equal(BookingContractStatus.Conflict, BookingModuleContract.GetBillableResult(noHandoff).Status);
    }
}
