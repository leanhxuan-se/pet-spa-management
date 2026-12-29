// Khai báo quy tắc kiểm tra dữ liệu khi cập nhật hồ sơ khách hàng.
using FluentValidation;
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Application.Validators;

internal sealed class UpdateCustomerRequestValidator : AbstractValidator<UpdateCustomerRequest>
{
    // Đăng ký các quy tắc kiểm tra từng trường của yêu cầu.
    public UpdateCustomerRequestValidator()
    {
        // Khai báo quy tắc riêng cho từng trường dữ liệu.
        RuleFor(x => x).Must(HasChanges).WithMessage("Cần cung cấp ít nhất một thông tin để cập nhật.");
        RuleFor(x => x.FullName!.Trim())
            .NotEmpty().WithMessage("Họ và tên không được để trống.")
            .MaximumLength(CustomerContact.FullNameMaxLength).WithMessage("Họ và tên tối đa 150 ký tự.")
            .OverridePropertyName(nameof(UpdateCustomerRequest.FullName))
            .When(x => x.FullName is not null);
        RuleFor(x => x.Phone).Must(CustomerContact.IsValidPhone)
            .WithMessage("Số điện thoại không đúng định dạng số di động Việt Nam.")
            .When(x => x.Phone is not null);
        RuleFor(x => CustomerContact.NormalizeEmail(x.Email))
            .EmailAddress().WithMessage("Địa chỉ email không đúng định dạng.")
            .MaximumLength(CustomerContact.EmailMaxLength).WithMessage("Email tối đa 255 ký tự.")
            .OverridePropertyName(nameof(UpdateCustomerRequest.Email));
        RuleFor(x => x.Gender).IsInEnum().WithMessage("Giới tính không hợp lệ.");
        RuleFor(x => x.DateOfBirth).LessThanOrEqualTo(_ => BusinessTime.Today)
            .WithMessage("Ngày sinh không thể lớn hơn ngày hiện tại.");
        RuleFor(x => x.AvatarUrl).MaximumLength(2048).WithMessage("Đường dẫn ảnh đại diện tối đa 2048 ký tự.");
        RuleFor(x => x.Note).MaximumLength(1024).WithMessage("Ghi chú tối đa 1024 ký tự.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Trạng thái khách hàng không hợp lệ.");
    }

    // Kiểm tra yêu cầu cập nhật có gửi ít nhất một trường cần sửa.
    private static bool HasChanges(UpdateCustomerRequest req)
        => req.FullName is not null || req.Gender is not null || req.DateOfBirth is not null || req.HasEmail ||
            req.Phone is not null || req.AvatarUrl is not null || req.Note is not null ||
            req.Status is not null;
}
