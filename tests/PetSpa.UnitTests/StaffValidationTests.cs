using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Operation.Application.Validators;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.UnitTests;

// Quy tắc dữ liệu hồ sơ nhân viên (BR-OPS-16) và nội dung thông báo theo giờ Việt Nam (D-12).
public sealed class StaffValidationTests
{
    private static readonly CreateStaffRequest ValidStaff = new("  Groomer  ", Gender.OTHER, null, "groomer@example.test",
        "+84901234567", "Groomer", StaffRole.STAFF, null, null, null, StaffStatus.ACTIVE);

    [Fact]
    public void Accepts_a_valid_profile()
        => Assert.True(new CreateStaffRequestValidator().Validate(ValidStaff).IsValid);

    [Fact]
    public void Reports_every_invalid_field_when_creating()
    {
        var result = new CreateStaffRequestValidator().Validate(new CreateStaffRequest(" ", (Gender)99,
            BusinessTime.Today.AddDays(1), "not-an-email", "abc", new string('x', 101), (StaffRole)99, null, null, null, (StaffStatus)99));

        Assert.Equal(["DateOfBirth", "Email", "FullName", "Gender", "Phone", "Position", "Role", "Status"],
            result.Errors.Select(error => error.PropertyName).ToHashSet().Order());
    }

    [Fact]
    public void Missing_required_text_is_an_error_not_an_exception()
    {
        var result = new CreateStaffRequestValidator().Validate(
            ValidStaff with { FullName = null!, Email = null!, Phone = null!, Position = null! });

        Assert.Equal(["Email", "FullName", "Phone", "Position"],
            result.Errors.Select(error => error.PropertyName).ToHashSet().Order());
    }

    [Fact]
    public void Patch_checks_only_the_fields_that_were_sent()
    {
        var validator = new UpdateStaffRequestValidator();

        Assert.True(validator.Validate(new UpdateStaffRequest { Note = null }).IsValid);
        Assert.True(validator.Validate(new UpdateStaffRequest { Position = "Senior groomer" }).IsValid);
        Assert.Equal(["Email", "FullName", "Phone", "Position"], validator
            .Validate(new UpdateStaffRequest { FullName = "", Email = "not-an-email", Phone = "abc", Position = "   " })
            .Errors.Select(error => error.PropertyName).ToHashSet().Order());
    }

    [Theory]
    [InlineData(StaffNotificationType.ASSIGNED)]
    [InlineData(StaffNotificationType.REASSIGNED)]
    [InlineData(StaffNotificationType.REMINDER)]
    public void Notification_shows_the_start_time_in_Vietnam(StaffNotificationType type)
    {
        // 18:30 UTC là 01:30 sáng hôm sau ở Việt Nam.
        var (_, message) = StaffNotificationService.BuildNotificationContent(
            7, "Bath room", new DateTime(2026, 12, 12, 18, 30, 0, DateTimeKind.Utc), type);

        Assert.Contains("01:30 ngày 13/12/2026", message);
        Assert.DoesNotContain("UTC", message);
    }
}
