// Định nghĩa dữ liệu hồ sơ khách hàng và thú cưng dùng để đặt lịch trả về cho bên gọi.
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Contracts.Dtos;

public sealed record BookingCustomerDto(
    long CustomerId,
    long PetId,
    string FullName,
    string Phone,
    string Species,
    decimal? WeightKg);
