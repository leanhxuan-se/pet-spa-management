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
    public static void Name<T>(this IRuleBuilder<T, string?> rule, int maxLength) => rule
        .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("Tên không được để trống.")
        .Must(name => name is null || name.Trim().Length <= maxLength).WithMessage($"Tên không được vượt quá {maxLength} ký tự.");

    // Trạng thái chỉ nhận các giá trị đã khai báo.
    public static void ResourceStatusValue<T>(this IRuleBuilder<T, ResourceStatus> rule) => rule
        .IsInEnum().WithMessage("Trạng thái phải là ACTIVE hoặc INACTIVE.");

    // Mã cấp cha phải dương; việc tồn tại được service kiểm tra.
    public static void ParentId<T>(this IRuleBuilder<T, long> rule) => rule
        .GreaterThan(0).WithMessage("Id phải lớn hơn 0.");

    // Cân nặng không bắt buộc; nếu có thì nằm trong numeric(6,2) và không âm.
    public static bool IsValidWeight(decimal? weight)
        => weight is null || (weight is >= 0 and <= MaxWeightKg && HasTwoDecimals(weight.Value));

    // Số có tối đa hai chữ số thập phân, khớp numeric(…, 2) trong database.
    public static bool HasTwoDecimals(decimal value) => decimal.Round(value, 2) == value;
}

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).Name(ResourceRules.CategoryNameMaxLength);
        RuleFor(x => x.Status).ResourceStatusValue();
    }
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
    public UpdateCategoryRequestValidator()
    {
        RuleFor(x => x.Name).Name(ResourceRules.CategoryNameMaxLength);
        RuleFor(x => x.Status).ResourceStatusValue();
    }
}

public sealed class SaveServiceRequestValidator : AbstractValidator<SaveServiceRequest>
{
    public SaveServiceRequestValidator()
    {
        RuleFor(x => x.ServiceName).Name(ResourceRules.ServiceNameMaxLength);
        RuleFor(x => x.Status).ResourceStatusValue();
        RuleFor(x => x.CategoryId).ParentId();
    }
}

public sealed class SaveServiceOptionRequestValidator : AbstractValidator<SaveServiceOptionRequest>
{
    private const string WeightMessage = "Cân nặng phải từ 0 đến 9999.99 kg và tối đa 2 chữ số thập phân.";

    public SaveServiceOptionRequestValidator()
    {
        RuleFor(x => x.ServiceId).ParentId();
        RuleFor(x => x.Status).ResourceStatusValue();
        RuleFor(x => x.Species).IsInEnum().WithMessage("Loài thú cưng không hợp lệ.");
        RuleFor(x => x.MinWeight)
            .Must(ResourceRules.IsValidWeight)
            .WithMessage(WeightMessage);
        RuleFor(x => x.MaxWeight)
            .Must(ResourceRules.IsValidWeight)
            .WithMessage(WeightMessage)
            .DependentRules(() => RuleFor(x => x.MaxWeight)
                .Must((request, max) => request.MinWeight is null || max is null || max >= request.MinWeight)
                .WithMessage("Cân nặng tối đa phải lớn hơn hoặc bằng cân nặng tối thiểu."));
        RuleFor(x => x.DurationMinutes).GreaterThan(0).WithMessage("Thời lượng phải lớn hơn 0 phút.");
        RuleFor(x => x.UnitPrice)
            .Must(price => price is >= 0 and <= ResourceRules.MaxUnitPrice && ResourceRules.HasTwoDecimals(price))
            .WithMessage("Đơn giá phải từ 0 đến 9999999999999999.99 VND và tối đa 2 chữ số thập phân.");
    }
}
