// Định nghĩa dữ liệu thông tin liên hệ lưu trên lịch hẹn trả về cho bên gọi.
namespace PetSpa.Modules.Customer.Contracts.Dtos;

public sealed record BookingContactDto(long CustomerId, string FullName, string Phone);
