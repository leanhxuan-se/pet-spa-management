// Định nghĩa dữ liệu khách hàng trả về cho bên gọi.
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Endpoints.Responses
{
    public record CustomerResponse(
         long Id,
         string FullName,
         Gender? Gender,
         DateOnly? DateOfBirth,
         string? Email,
         string Phone,
         string? AvatarUrl,
         string? Note,
         ICollection<PetResponse>? Pets,
         CustomerStatus Status = CustomerStatus.ACTIVE
    );
}
