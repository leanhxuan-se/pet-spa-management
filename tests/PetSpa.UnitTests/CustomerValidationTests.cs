using PetSpa.Modules.Customer.Application;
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
    public void Pet_patch_accepts_clearing_the_special_note_and_limits_its_length()
    {
        var validator = new UpdatePetRequestValidator();

        Assert.True(validator.Validate(new UpdatePetRequest { SpecialNote = null }).IsValid);
        Assert.False(validator.Validate(new UpdatePetRequest { SpecialNote = new string('x', 1025) }).IsValid);
    }

    [Theory]
    [InlineData("0901 234.567", "0901234567")]
    [InlineData("+84 901-234", "0901234")]
    [InlineData("4567", "4567")]
    [InlineData("Lan", null)]
    [InlineData("Lan 2", null)]
    [InlineData("-", null)]
    public void Search_keyword_is_a_phone_only_when_it_has_digits_and_separators(string keyword, string? digits)
        => Assert.Equal(digits, CustomerContact.PhoneSearchDigits(keyword));

    [Fact]
    public void Pet_patch_requires_at_least_one_field()
        => Assert.False(new UpdatePetRequestValidator().Validate(new UpdatePetRequest()).IsValid);
}
