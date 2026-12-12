using PetSpa.Modules.Operation.Application;

namespace PetSpa.UnitTests;

// Khoảng ngày của các danh sách cá nhân /api/me (D-18).
public sealed class PersonalDateWindowTests
{
    private static readonly DateOnly Today = new(2026, 12, 12);

    [Fact]
    public void Defaults_to_the_days_around_today()
    {
        Assert.True(PersonalDateWindow.TryRead(null, null, Today, out var window, out _));
        Assert.Equal(new PersonalDateWindow(new(2026, 12, 5), new(2027, 1, 11)), window);
    }

    [Fact]
    public void One_bound_sets_the_other_at_the_default_distance()
    {
        Assert.True(PersonalDateWindow.TryRead(new(2026, 1, 1), null, Today, out var fromOnly, out _));
        Assert.Equal(new DateOnly(2026, 2, 7), fromOnly.To);
        Assert.True(PersonalDateWindow.TryRead(null, new(2026, 2, 7), Today, out var toOnly, out _));
        Assert.Equal(new DateOnly(2026, 1, 1), toOnly.From);
    }

    [Fact]
    public void Covers_whole_Vietnam_days_in_UTC()
    {
        Assert.True(PersonalDateWindow.TryRead(Today, Today, Today, out var window, out _));
        Assert.Equal(new DateTime(2026, 12, 11, 17, 0, 0, DateTimeKind.Utc), window.StartUtc);
        Assert.Equal(new DateTime(2026, 12, 12, 17, 0, 0, DateTimeKind.Utc), window.EndUtc);
    }

    [Theory]
    [InlineData("2026-12-12", "2026-12-11", "to")]
    [InlineData("2026-01-01", "2026-04-03", "to")] // 93 ngày
    [InlineData("0001-01-01", null, "from")]
    [InlineData(null, "9999-12-31", "to")]
    public void Rejects_reversed_long_or_extreme_ranges(string? from, string? to, string field)
    {
        Assert.False(PersonalDateWindow.TryRead(from is null ? null : DateOnly.Parse(from),
            to is null ? null : DateOnly.Parse(to), Today, out _, out var errors));
        Assert.Equal([field], errors.Keys);
    }

    [Fact]
    public void Accepts_the_longest_range()
        => Assert.True(PersonalDateWindow.TryRead(new(2026, 1, 1), new(2026, 4, 2), Today, out _, out _));
}
