// Khai báo các thao tác truy vấn và ghi dữ liệu lịch hẹn mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Application.Dtos;
using BookingEntity = PetSpa.Modules.Booking.Domain.Entities.Booking;

namespace PetSpa.Modules.Booking.Application.Abstractions;

internal interface IBookingRepository
{
    // Đọc lịch hẹn theo mã và trả kết quả tìm thấy.
    Task<BookingEntity?> GetByIdAsync(long id, CancellationToken ct);
    // Khóa hàng lịch hẹn đến hết giao dịch rồi đọc lịch kèm chi tiết để cập nhật (D-28).
    Task<BookingEntity?> GetForUpdateAsync(long id, CancellationToken ct);
    // Truy vấn lịch hẹn theo bộ lọc và khóa phân trang.
    Task<IReadOnlyList<BookingEntity>> ReadPageAsync(
        BookingListQuery query, BookingCursor? after, int limit, CancellationToken ct);
    // Chạy một thao tác lưu lịch trong giao dịch.
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct);

    // Đưa bản ghi mới vào danh sách chờ lưu.
    void Add(BookingEntity booking);
    // Xóa chi tiết dịch vụ khỏi danh sách được lưu.
    void RemoveDetail(BookingDetail detail);
    // Ghi các thay đổi đang được theo dõi xuống cơ sở dữ liệu.
    Task SaveChangesAsync(CancellationToken ct);
}
