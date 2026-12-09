// Định nghĩa dữ liệu thú cưng trả về cho bên gọi.
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Endpoints.Responses
{
    public record PetResponse
    (
        long Id,
        long CustomerId,
        string Name,
        Species Species,
        decimal? Weight,
        decimal? Height,
        Gender? Gender,
        DateOnly? DateOfBirth,
        PetStatus Status,
        string? SpecialNote
    );
}
