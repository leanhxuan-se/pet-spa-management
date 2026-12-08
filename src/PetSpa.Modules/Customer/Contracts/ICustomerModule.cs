// Khai báo cách xác minh thú cưng và đọc thông tin liên hệ khi đặt lịch.
using PetSpa.Modules.Customer.Contracts.Dtos;

namespace PetSpa.Modules.Customer.Contracts;

public interface ICustomerModule
{
    // Kiểm tra thú cưng thuộc khách hàng.
    Task<bool> PetBelongsToCustomerAsync(long petId, long customerId, CancellationToken ct);

    // Lấy thông tin chủ nuôi và thú cưng đang hoạt động để tạo lịch hẹn.
    Task<BookingCustomerDto?> GetBookingCustomerAsync(
        long customerId, long petId, CancellationToken cancellationToken = default);

    // Lấy tên và số điện thoại của khách hàng đang hoạt động để điền liên hệ lịch hẹn.
    Task<BookingContactDto?> GetBookingContactAsync(long customerId, CancellationToken ct = default);
}
