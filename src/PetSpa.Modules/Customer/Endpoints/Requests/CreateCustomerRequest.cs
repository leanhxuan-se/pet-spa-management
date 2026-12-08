// Định nghĩa dữ liệu gửi lên khi tạo khách hàng.
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Endpoints.Requests
{
    public record CreateCustomerRequest(
        string FullName,
        string Phone,
        Gender? Gender = null,
        DateOnly? DateOfBirth = null,
        string? Email = null,
        CustomerStatus Status = CustomerStatus.ACTIVE
   );
}
