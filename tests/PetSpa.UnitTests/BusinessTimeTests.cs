using PetSpa.SharedKernel.Domain;

namespace PetSpa.UnitTests;

// Ca làm theo giờ Việt Nam phải khớp với mốc UTC của phiên (D-12).
public sealed class BusinessTimeTests
{
    [Fact]
    public void Utc_instant_maps_to_vietnam_date_and_time()
    {
        // 02:00 UTC là 09:00 giờ Việt Nam cùng ngày.
        var utc = new DateTime(2026, 12, 11, 2, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 12, 11), BusinessTime.DateOf(utc));
        Assert.Equal(new TimeOnly(9, 0), BusinessTime.TimeOf(utc));
    }

    [Fact]
    public void Late_utc_evening_is_next_day_in_vietnam()
    {
        // 18:30 UTC đã sang ngày hôm sau ở Việt Nam.
        var utc = new DateTime(2026, 12, 11, 18, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateOnly(2026, 12, 12), BusinessTime.DateOf(utc));
        Assert.Equal(new TimeOnly(1, 30), BusinessTime.TimeOf(utc));
    }

    [Fact]
    public void Shift_time_round_trips_through_utc()
    {
        var date = new DateOnly(2026, 12, 11);
        var utc = BusinessTime.ToUtc(date, new TimeOnly(9, 0));
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(new DateTime(2026, 12, 11, 2, 0, 0, DateTimeKind.Utc), utc);
        Assert.Equal(date, BusinessTime.DateOf(utc));
        Assert.Equal(new TimeOnly(9, 0), BusinessTime.TimeOf(utc));
    }

    [Fact]
    public void Morning_session_crossing_utc_midnight_stays_on_one_business_day()
    {
        // 06:30–07:30 giờ Việt Nam vắt qua 00:00 UTC nhưng vẫn là một ngày nghiệp vụ.
        var start = new DateTime(2026, 12, 11, 23, 30, 0, DateTimeKind.Utc);
        var end = start.AddHours(1);
        Assert.NotEqual(DateOnly.FromDateTime(start), DateOnly.FromDateTime(end));
        Assert.Equal(BusinessTime.DateOf(start), BusinessTime.DateOf(end));
    }
}
