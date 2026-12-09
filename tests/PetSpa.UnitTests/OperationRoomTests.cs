using PetSpa.Modules.Operation.Application.Services;

namespace PetSpa.UnitTests;

// Tên và loại phòng bắt buộc, được bỏ khoảng trắng đầu cuối và không vượt độ dài cột (OPS-01).
public sealed class OperationRoomTests
{
    [Fact]
    public void Trims_a_valid_value()
    {
        var errors = new Dictionary<string, string[]>();
        var value = RoomService.ValidateText("  Bath room  ", "roomName", "Tên phòng", 100, errors);

        Assert.Empty(errors);
        Assert.Equal("Bath room", value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_missing_or_blank_value(string? input)
    {
        var errors = new Dictionary<string, string[]>();
        RoomService.ValidateText(input, "roomName", "Tên phòng", 100, errors);

        Assert.Equal(["roomName"], errors.Keys);
    }

    [Fact]
    public void Rejects_value_longer_than_the_column()
    {
        var errors = new Dictionary<string, string[]>();
        RoomService.ValidateText(new string('x', 51), "roomType", "Loại phòng", 50, errors);
        RoomService.ValidateText(new string('x', 50), "ok", "Loại phòng", 50, errors);

        Assert.Equal(["roomType"], errors.Keys);
    }
}
