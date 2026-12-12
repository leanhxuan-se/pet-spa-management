// Khai báo cách xác minh thú cưng và đọc thông tin liên hệ khi đặt lịch.
using PetSpa.Modules.Customer.Contracts.Dtos;

namespace PetSpa.Modules.Customer.Contracts;

public interface ICustomerModule
{
    // Lấy thông tin chủ nuôi và thú cưng đang hoạt động để tạo lịch hẹn.
    Task<BookingCustomerDto?> GetBookingCustomerAsync(
        long customerId, long petId, CancellationToken cancellationToken = default);

    // Lấy tên và số điện thoại của khách hàng đang hoạt động để điền liên hệ lịch hẹn.
    Task<BookingContactDto?> GetBookingContactAsync(long customerId, CancellationToken ct = default);

    // Lấy tên, loài, cân nặng và ghi chú đặc biệt của thú cưng, kể cả thú cưng đã ngừng hoạt động (lịch cũ vẫn cần hiển thị).
    Task<IReadOnlyList<PetCareInfoDto>> GetPetCareInfosAsync(IReadOnlyCollection<long> petIds, CancellationToken ct = default);
}
