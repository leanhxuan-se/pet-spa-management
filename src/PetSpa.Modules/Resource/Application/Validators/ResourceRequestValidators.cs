// Khai báo quy tắc kiểm tra dữ liệu gửi lên khi tạo hoặc sửa danh mục, dịch vụ và tùy chọn dịch vụ.
// Các kiểm tra cần dữ liệu trong database (cấp cha tồn tại, trùng tên) vẫn nằm trong service.
using FluentValidation;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.Modules.Resource.Endpoints.Requests;

namespace PetSpa.Modules.Resource.Application.Validators;

internal static class ResourceRules
{
    public const int CategoryNameMaxLength = 100;
    public const int ServiceNameMaxLength = 150;
    public const decimal MaxWeightKg = 9999.99m;
    public const decimal MaxUnitPrice = 9999999999999999.99m;

    // Tên bắt buộc, không vượt độ dài sau khi bỏ khoảng trắng hai đầu.
    public static IRuleBuilderOptions<T, string?> Name<T>(this IRuleBuilder<T, string?> rule, int maxLength) => rule
        .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("Tên không được để trống.")
        .Must(name => name is null || name.Trim().Length <= maxLength).WithMessage($"Tên không được vượt quá {maxLength} ký tự.");

    // Trạng thái chỉ nhận các giá trị đã khai báo.
    public static IRuleBuilderOptions<T, ResourceStatus> ResourceStatusValue<T>(this IRuleBuilder<T, ResourceStatus> rule) => rule
        .IsInEnum().WithMessage("Trạng thái phải là ACTIVE hoặc INACTIVE.");

    // Mã cấp cha phải dương; việc tồn tại được service kiểm tra.
    public static IRuleBuilderOptions<T, long> ParentId<T>(this IRuleBuilder<T, long> rule) => rule
        .GreaterThan(0).WithMessage("Id phải lớn hơn 0.");

    // Cân nặng không bắt buộc; nếu có thì nằm trong numeric(6,2) và không âm.
    public static bool IsValidWeight(decimal? weight)
        => weight is null || (weight is >= 0 and <= MaxWeightKg && HasTwoDecimals(weight.Value));

    // Số có tối đa hai chữ số thập phân, khớp numeric(…, 2) trong database.
    public static bool HasTwoDecimals(decimal value) => decimal.Round(value, 2) == value;

    // Cận trên không nhỏ hơn cận dưới khi cả hai đều có.
    public static bool IsWeightRange(decimal? min, decimal? max) => min is null || max is null || max >= min;

    // Đơn giá không âm, vừa numeric(18,2).
    public static bool IsValidPrice(decimal price)
        => price is >= 0 and <= MaxUnitPrice && HasTwoDecimals(price);

    public const string EmptyPatchMessage = "Cần gửi ít nhất một trường cần sửa.";
    public const string SpeciesMessage = "Loài thú cưng không hợp lệ.";
    public const string WeightMessage = "Cân nặng phải từ 0 đến 9999.99 kg và tối đa 2 chữ số thập phân.";
    public const string WeightRangeMessage = "Cân nặng tối đa phải lớn hơn hoặc bằng cân nặng tối thiểu.";
    public const string DurationMessage = "Thời lượng phải lớn hơn 0 phút.";
    public const int SuggestionDescriptionMinLength = 3;
    public const int SuggestionDescriptionMaxLength = 500;
    public const string PriceMessage = "Đơn giá phải từ 0 đến 9999999999999999.99 VND và tối đa 2 chữ số thập phân.";
}

internal sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).Name(ResourceRules.CategoryNameMaxLength);
        RuleFor(x => x.Status).ResourceStatusValue();
    }
}

internal sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(x => x).Must(x => x.Name is not null || x.HasDescription || x.Status is not null)
            .WithMessage(ResourceRules.EmptyPatchMessage).OverridePropertyName("body");
        RuleFor(x => x.Name).Name(ResourceRules.CategoryNameMaxLength).When(x => x.Name is not null);
        RuleFor(x => x.Status!.Value).ResourceStatusValue().OverridePropertyName(nameof(UpdateCategoryRequest.Status))
            .When(x => x.Status is not null);
    }
}

internal sealed class CreateServiceRequestValidator : AbstractValidator<CreateServiceRequest>
{
    public CreateServiceRequestValidator()
    {
        RuleFor(x => x.ServiceName).Name(ResourceRules.ServiceNameMaxLength);
        RuleFor(x => x.Status).ResourceStatusValue();
    }
}

internal sealed class UpdateServiceRequestValidator : AbstractValidator<UpdateServiceRequest>
{
    public UpdateServiceRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => x.CategoryId is not null || x.ServiceName is not null || x.HasDescription || x.Status is not null)
            .WithMessage(ResourceRules.EmptyPatchMessage).OverridePropertyName("body");
        RuleFor(x => x.ServiceName).Name(ResourceRules.ServiceNameMaxLength).When(x => x.ServiceName is not null);
        RuleFor(x => x.Status!.Value).ResourceStatusValue().OverridePropertyName(nameof(UpdateServiceRequest.Status))
            .When(x => x.Status is not null);
        RuleFor(x => x.CategoryId!.Value).ParentId().OverridePropertyName(nameof(UpdateServiceRequest.CategoryId))
            .When(x => x.CategoryId is not null);
    }
}

internal sealed class CreateServiceOptionRequestValidator : AbstractValidator<CreateServiceOptionRequest>
{
    public CreateServiceOptionRequestValidator()
    {
        RuleFor(x => x.Status).ResourceStatusValue();
        RuleFor(x => x.Species).IsInEnum().WithMessage(ResourceRules.SpeciesMessage);
        RuleFor(x => x.MinWeight).Must(ResourceRules.IsValidWeight).WithMessage(ResourceRules.WeightMessage);
        RuleFor(x => x.MaxWeight)
            .Must(ResourceRules.IsValidWeight)
            .WithMessage(ResourceRules.WeightMessage)
            .DependentRules(() => RuleFor(x => x.MaxWeight)
                .Must((request, max) => ResourceRules.IsWeightRange(request.MinWeight, max))
                .WithMessage(ResourceRules.WeightRangeMessage));
        RuleFor(x => x.DurationMinutes).GreaterThan(0).WithMessage(ResourceRules.DurationMessage);
        RuleFor(x => x.UnitPrice).Must(ResourceRules.IsValidPrice).WithMessage(ResourceRules.PriceMessage);
    }
}

internal sealed class SuggestServicesRequestValidator : AbstractValidator<SuggestServicesRequest>
{
    public SuggestServicesRequestValidator()
    {
        RuleFor(x => x.Description)
            .Must(text => text?.Trim().Length is >= ResourceRules.SuggestionDescriptionMinLength
                and <= ResourceRules.SuggestionDescriptionMaxLength)
            .WithMessage($"Mô tả nhu cầu phải từ {ResourceRules.SuggestionDescriptionMinLength} " +
                $"đến {ResourceRules.SuggestionDescriptionMaxLength} ký tự.");
        RuleFor(x => x.Species).NotNull().WithMessage("Loài thú cưng là bắt buộc.")
            .IsInEnum().WithMessage(ResourceRules.SpeciesMessage);
        RuleFor(x => x.Weight).Must(ResourceRules.IsValidWeight).WithMessage(ResourceRules.WeightMessage);
    }
}

// Kiểm tra từng trường được gửi; khoảng cân nặng sau khi ghép với giá trị đang lưu do service kiểm tra.
internal sealed class UpdateServiceOptionRequestValidator : AbstractValidator<UpdateServiceOptionRequest>
{
    public UpdateServiceOptionRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => x.Species is not null || x.HasMinWeight || x.HasMaxWeight || x.DurationMinutes is not null ||
                x.UnitPrice is not null || x.Status is not null)
            .WithMessage(ResourceRules.EmptyPatchMessage).OverridePropertyName("body");
        RuleFor(x => x.Status!.Value).ResourceStatusValue().OverridePropertyName(nameof(UpdateServiceOptionRequest.Status))
            .When(x => x.Status is not null);
        RuleFor(x => x.Species).IsInEnum().WithMessage(ResourceRules.SpeciesMessage);
        RuleFor(x => x.MinWeight).Must(ResourceRules.IsValidWeight).WithMessage(ResourceRules.WeightMessage);
        RuleFor(x => x.MaxWeight)
            .Must(ResourceRules.IsValidWeight)
            .WithMessage(ResourceRules.WeightMessage)
            .DependentRules(() => RuleFor(x => x.MaxWeight)
                .Must((request, max) => ResourceRules.IsWeightRange(request.MinWeight, max))
                .WithMessage(ResourceRules.WeightRangeMessage));
        RuleFor(x => x.DurationMinutes).GreaterThan(0).WithMessage(ResourceRules.DurationMessage);
        RuleFor(x => x.UnitPrice!.Value).Must(ResourceRules.IsValidPrice).WithMessage(ResourceRules.PriceMessage)
            .OverridePropertyName(nameof(UpdateServiceOptionRequest.UnitPrice))
            .When(x => x.UnitPrice is not null);
    }
}
