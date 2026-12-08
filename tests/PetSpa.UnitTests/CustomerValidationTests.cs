using PetSpa.Modules.Customer.Application.Validators;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.Modules.Customer.Endpoints.Requests;

namespace PetSpa.UnitTests;

// Quy tắc dữ liệu khi tạo hồ sơ khách hàng (BR-CUS-01..03).
public sealed class CustomerValidationTests
{
    private static readonly CreateCustomerRequest ValidCustomer =
        new("  Customer  ", "+84901234567", Email: " Customer@example.test ");

    [Fact]
    public void Accepts_valid_profile_with_surrounding_whitespace()
        => Assert.True(new CreateCustomerRequestValidator().Validate(ValidCustomer).IsValid);

    [Fact]
    public void Rejects_empty_name_invalid_phone_and_inactive_new_profile()
    {
        var result = new CreateCustomerRequestValidator().Validate(
            ValidCustomer with { FullName = " ", Phone = "123", Status = CustomerStatus.INACTIVE });

        Assert.Equal(["FullName", "Phone", "Status"], result.Errors.Select(e => e.PropertyName).ToHashSet().Order());
    }

    [Fact]
    public void Special_note_route_limits_note_length()
    {
        var validator = new UpdatePetSpecialNoteRequestValidator();

        Assert.True(validator.Validate(new UpdatePetSpecialNoteRequest(null)).IsValid);
        Assert.False(validator.Validate(new UpdatePetSpecialNoteRequest(new string('x', 1025))).IsValid);
    }
}
