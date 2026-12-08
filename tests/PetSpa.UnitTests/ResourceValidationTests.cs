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
    public void Service_requires_a_positive_category_id()
        => Assert.Contains("CategoryId",
            new SaveServiceRequestValidator().Validate(new SaveServiceRequest(0, "Bath")).ToDictionary().Keys);

    [Fact]
    public void Option_accepts_an_open_minimum_weight()
        => Assert.True(new SaveServiceOptionRequestValidator()
            .Validate(new SaveServiceOptionRequest(1, Species.DOG, null, 10m, 30, 100_000.25m)).IsValid);

    [Fact]
    public void Option_rejects_inverted_weights_zero_duration_and_sub_dong_prices()
    {
        var errors = new SaveServiceOptionRequestValidator()
            .Validate(new SaveServiceOptionRequest(1, Species.DOG, 10m, 5m, 0, 1.001m)).ToDictionary();

        Assert.Equal(["DurationMinutes", "MaxWeight", "UnitPrice"], errors.Keys.Order());
    }
}
