// Định nghĩa dữ liệu thú cưng trả về cho bên gọi.
using PetSpa.Modules.Customer.Domain.Enums;

namespace PetSpa.Modules.Customer.Endpoints.Responses
{
    public record PetResponse
    (
        long Id,
        long CustomersId,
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
