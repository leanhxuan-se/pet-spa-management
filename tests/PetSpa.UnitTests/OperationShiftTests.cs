using PetSpa.Modules.Operation.Application.Services;

namespace PetSpa.UnitTests;

// Ca làm thuộc một ngày và giờ kết thúc sau giờ bắt đầu (BR-OPS-03).
public sealed class OperationShiftTests
{
    [Fact]
    public void Accepts_a_shift_within_one_day()
    {
        var errors = new Dictionary<string, string[]>();
        StaffShiftService.ValidateShiftDateAndTime(new DateOnly(2026, 1, 1), new TimeOnly(9, 0), new TimeOnly(12, 0), errors);

        Assert.Empty(errors);
    }

    [Fact]
    public void Rejects_sentinel_date_and_zero_length_shift()
    {
        var errors = new Dictionary<string, string[]>();
        StaffShiftService.ValidateShiftDateAndTime(DateOnly.MinValue, new TimeOnly(9, 0), new TimeOnly(9, 0), errors);

        Assert.Equal(["shiftDate", "time"], errors.Keys.Order());
    }
}
