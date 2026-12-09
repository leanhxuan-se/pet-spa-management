// Khai báo quy tắc kiểm tra ghi chú đặc biệt gửi qua tuyến riêng của lễ tân.
using FluentValidation;
using PetSpa.Modules.Customer.Endpoints.Requests;

namespace PetSpa.Modules.Customer.Application.Validators;

public sealed class UpdatePetSpecialNoteRequestValidator : AbstractValidator<UpdatePetSpecialNoteRequest>
{
    // Dùng cùng giới hạn độ dài với tuyến sửa hồ sơ thú cưng.
    public UpdatePetSpecialNoteRequestValidator()
        => RuleFor(x => x.SpecialNote).MaximumLength(1024).WithMessage("Ghi chú đặc biệt tối đa 1024 ký tự.");
}
