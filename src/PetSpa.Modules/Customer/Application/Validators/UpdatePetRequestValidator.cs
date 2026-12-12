// Khai báo quy tắc kiểm tra dữ liệu khi cập nhật hồ sơ thú cưng.
using FluentValidation;
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.Modules.Customer.Infrastructure.Persistence.Configurations;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Application.Validators;

public sealed class UpdatePetRequestValidator : AbstractValidator<UpdatePetRequest>
{
    // Đăng ký các quy tắc kiểm tra từng trường của yêu cầu.
    public UpdatePetRequestValidator()
    {
        // Khai báo quy tắc riêng cho từng trường dữ liệu.
        RuleFor(x => x).Must(HasChanges).WithMessage("Cần cung cấp ít nhất một thông tin để cập nhật.");
        RuleFor(x => x.Name!.Trim())
            .NotEmpty().WithMessage("Tên pet không được để trống.")
            .MaximumLength(PetConfiguration.NameMaxLength).WithMessage("Tên pet tối đa 100 ký tự.")
            .OverridePropertyName(nameof(UpdatePetRequest.Name))
            .When(x => x.Name is not null);
        RuleFor(x => x.Species).IsInEnum().WithMessage("Loài thú cưng không hợp lệ.");
        RuleFor(x => x.Gender).IsInEnum().WithMessage("Giới tính không hợp lệ.");
        RuleFor(x => x.DateOfBirth).LessThanOrEqualTo(_ => BusinessTime.Today)
            .WithMessage("Ngày sinh không thể lớn hơn ngày hiện tại.");
        RuleFor(x => x.Weight)
            .GreaterThan(0).WithMessage("Cân nặng phải là số dương.")
            .PrecisionScale(6, 2, ignoreTrailingZeros: true).WithMessage("Cân nặng tối đa 4 chữ số nguyên và 2 chữ số thập phân.");
        RuleFor(x => x.Height)
            .GreaterThan(0).WithMessage("Chiều cao phải là số dương.")
            .PrecisionScale(6, 2, ignoreTrailingZeros: true).WithMessage("Chiều cao tối đa 4 chữ số nguyên và 2 chữ số thập phân.");
        RuleFor(x => x.SpecialNote).MaximumLength(1024).WithMessage("Ghi chú đặc biệt tối đa 1024 ký tự.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Trạng thái thú cưng không hợp lệ.");
    }

    // Kiểm tra yêu cầu cập nhật có gửi ít nhất một trường cần sửa.
    private static bool HasChanges(UpdatePetRequest req)
        => req.Name is not null || req.Species is not null || req.Gender is not null || req.Weight is not null ||
            req.Height is not null || req.DateOfBirth is not null || req.HasSpecialNote || req.Status is not null;
}
