using PetSpa.Modules.Resource.Application.Validators;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.UnitTests;

// Quy tắc dữ liệu của danh mục, dịch vụ và tùy chọn dịch vụ (BR-RES-01..04).
public sealed class ResourceValidationTests
{
    [Fact]
    public void Category_name_length_is_checked_after_trimming()
        => Assert.True(new CreateCategoryRequestValidator()
            .Validate(new CreateCategoryRequest("  " + new string('a', 100) + "  ")).IsValid);

    [Fact]
    public void Category_rejects_overlong_name_and_unknown_status()
    {
        var errors = new CreateCategoryRequestValidator()
            .Validate(new CreateCategoryRequest(new string('a', 101), Status: (ResourceStatus)999)).ToDictionary();

        Assert.Equal(["Name", "Status"], errors.Keys.Order());
    }

    [Fact]
    public void Service_patch_requires_a_positive_category_id_when_moving()
        => Assert.Contains("CategoryId",
            new UpdateServiceRequestValidator().Validate(new UpdateServiceRequest { CategoryId = 0 }).ToDictionary().Keys);

    [Fact]
    public void Patch_requests_require_at_least_one_field()
    {
        Assert.Contains("body", new UpdateCategoryRequestValidator().Validate(new UpdateCategoryRequest()).ToDictionary().Keys);
        Assert.Contains("body", new UpdateServiceRequestValidator().Validate(new UpdateServiceRequest()).ToDictionary().Keys);
        Assert.Contains("body", new UpdateServiceOptionRequestValidator().Validate(new UpdateServiceOptionRequest()).ToDictionary().Keys);
    }

    [Fact]
    public void Category_patch_can_clear_the_description_only()
        => Assert.True(new UpdateCategoryRequestValidator().Validate(new UpdateCategoryRequest { Description = null }).IsValid);

    [Fact]
    public void Option_accepts_an_open_minimum_weight()
        => Assert.True(new CreateServiceOptionRequestValidator()
            .Validate(new CreateServiceOptionRequest(Species.DOG, null, 10m, 30, 100_000.25m)).IsValid);

    [Fact]
    public void Option_rejects_inverted_weights_zero_duration_and_sub_dong_prices()
    {
        var errors = new CreateServiceOptionRequestValidator()
            .Validate(new CreateServiceOptionRequest(Species.DOG, 10m, 5m, 0, 1.001m)).ToDictionary();

        Assert.Equal(["DurationMinutes", "MaxWeight", "UnitPrice"], errors.Keys.Order());
    }

    [Fact]
    public void Option_patch_checks_only_the_fields_sent()
    {
        var validator = new UpdateServiceOptionRequestValidator();

        Assert.True(validator.Validate(new UpdateServiceOptionRequest { UnitPrice = 120_000m }).IsValid);
        Assert.Equal(["DurationMinutes", "UnitPrice"], validator
            .Validate(new UpdateServiceOptionRequest { DurationMinutes = 0, UnitPrice = -1m }).ToDictionary().Keys.Order());
    }
}
