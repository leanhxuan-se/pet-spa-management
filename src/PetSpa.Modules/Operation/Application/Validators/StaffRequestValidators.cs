// Khai báo quy tắc kiểm tra dữ liệu gửi lên khi tạo hoặc sửa hồ sơ nhân viên.
// Kiểm tra quyền, trùng email/số điện thoại và body rỗng vẫn nằm trong service và database.
using FluentValidation;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Application.Validators;

internal static class StaffRules
{
    // Khớp độ dài cột trong StaffConfiguration.
    public const int FullNameMaxLength = 150;
    public const int EmailMaxLength = 255;
    public const int PositionMaxLength = 100;

    // Văn bản bắt buộc, không vượt độ dài sau khi bỏ khoảng trắng hai đầu.
    public static IRuleBuilderOptions<T, string?> RequiredText<T>(this IRuleBuilder<T, string?> rule, string label, int maxLength) => rule
        .Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage($"{label} không được để trống.")
        .Must(value => value is null || value.Trim().Length <= maxLength).WithMessage($"{label} tối đa {maxLength} ký tự.");

    public static IRuleBuilderOptions<T, string?> StaffEmail<T>(this IRuleBuilder<T, string?> rule) => rule
        .RequiredText("Email", EmailMaxLength)
        .EmailAddress().WithMessage("Địa chỉ email không đúng định dạng.");

    // Số điện thoại nhân viên cũng là số đăng nhập nên dùng cùng quy tắc với tài khoản.
    public static IRuleBuilderOptions<T, string?> StaffPhone<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(phone => phone is not null && AccountPhone.IsVietnameseMobile(phone))
        .WithMessage("Số điện thoại không đúng định dạng số di động Việt Nam.");

    public static IRuleBuilderOptions<T, DateOnly?> NotInFuture<T>(this IRuleBuilder<T, DateOnly?> rule) => rule
        .Must(date => date is null || date <= BusinessTime.Today).WithMessage("Ngày sinh không thể lớn hơn ngày hiện tại.");
}

internal sealed class CreateStaffRequestValidator : AbstractValidator<CreateStaffRequest>
{
    public CreateStaffRequestValidator()
    {
        RuleFor(x => x.FullName).RequiredText("Họ và tên", StaffRules.FullNameMaxLength);
        RuleFor(x => x.Email).StaffEmail();
        RuleFor(x => x.Phone).StaffPhone();
        RuleFor(x => x.Position).RequiredText("Chức vụ", StaffRules.PositionMaxLength);
        RuleFor(x => x.DateOfBirth).NotInFuture();
        RuleFor(x => x.Gender).IsInEnum().WithMessage("Giới tính không hợp lệ.");
        RuleFor(x => x.Role).IsInEnum().WithMessage("Vai trò không hợp lệ.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Trạng thái nhân viên không hợp lệ.");
    }
}

// Nhân sự tự sửa hồ sơ của mình: cùng quy tắc trường với UpdateStaffRequestValidator, chỉ kiểm tra trường được gửi.
internal sealed class UpdateMyProfileRequestValidator : AbstractValidator<UpdateMyProfileRequest>
{
    public UpdateMyProfileRequestValidator()
    {
        RuleFor(x => x.FullName).RequiredText("Họ và tên", StaffRules.FullNameMaxLength).When(x => x.FullName is not null);
        RuleFor(x => x.Email).StaffEmail().When(x => x.Email is not null);
        RuleFor(x => x.Phone).StaffPhone().When(x => x.Phone is not null);
        RuleFor(x => x.DateOfBirth).NotInFuture();
        RuleFor(x => x.Gender).IsInEnum().WithMessage("Giới tính không hợp lệ.");
    }
}

// Chỉ kiểm tra trường được gửi; trường null được coi là không gửi.
internal sealed class UpdateStaffRequestValidator : AbstractValidator<UpdateStaffRequest>
{
    public UpdateStaffRequestValidator()
    {
        RuleFor(x => x.FullName).RequiredText("Họ và tên", StaffRules.FullNameMaxLength).When(x => x.FullName is not null);
        RuleFor(x => x.Email).StaffEmail().When(x => x.Email is not null);
        RuleFor(x => x.Phone).StaffPhone().When(x => x.Phone is not null);
        RuleFor(x => x.Position).RequiredText("Chức vụ", StaffRules.PositionMaxLength).When(x => x.Position is not null);
        RuleFor(x => x.DateOfBirth).NotInFuture();
        RuleFor(x => x.Gender).IsInEnum().WithMessage("Giới tính không hợp lệ.");
        RuleFor(x => x.Role).IsInEnum().WithMessage("Vai trò không hợp lệ.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Trạng thái nhân viên không hợp lệ.");
    }
}
