// Triển khai các thao tác truy vấn và ghi dữ liệu lịch hẹn qua EF Core.
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PetSpa.Modules.Booking.Application.Abstractions;
using PetSpa.Modules.Booking.Application.Dtos;
using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Booking.Domain.Exceptions;
using PetSpa.SharedKernel.Domain;
using BookingEntity = PetSpa.Modules.Booking.Domain.Entities.Booking;

namespace PetSpa.Modules.Booking.Infrastructure.Persistence.Repositories;

internal sealed class BookingRepository(BookingDbContext db) : IBookingRepository
{
    // Đọc lịch hẹn theo mã và trả kết quả tìm thấy.
    public Task<BookingEntity?> GetByIdAsync(long id, CancellationToken ct)
        => db.Bookings.AsNoTracking().Include(b => b.BookingDetails).SingleOrDefaultAsync(b => b.Id == id, ct);

    // Khóa hàng lịch hẹn đến hết giao dịch rồi mới đọc lịch kèm chi tiết (D-28).
    // Yêu cầu đến sau chờ ở câu khóa, nên luôn thấy trạng thái mà yêu cầu trước vừa lưu.
    public async Task<BookingEntity?> GetForUpdateAsync(long id, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"SELECT id FROM booking.booking WHERE id = {id} FOR UPDATE", ct);
        return await db.Bookings.Include(b => b.BookingDetails).SingleOrDefaultAsync(b => b.Id == id, ct);
    }

    // Áp dụng bộ lọc và cursor rồi đọc lịch hẹn cùng các dòng chi tiết.
    public async Task<IReadOnlyList<BookingEntity>> ReadPageAsync(
        BookingListQuery filters, BookingCursor? after, int limit, CancellationToken ct)
    {
        // Khởi tạo truy vấn chỉ đọc và áp dụng các bộ lọc.
        var bookings = db.Bookings.AsNoTracking();
        if (filters.Date is { } day)
        {
            var midnight = BusinessTime.ToUtc(day, TimeOnly.MinValue);
            bookings = bookings.Where(b => b.BookingTime >= midnight && b.BookingTime < midnight.AddDays(1));
        }
        if (filters.Status is { } status)
            bookings = bookings.Where(b => b.Status == status);
        if (filters.CustomerId is { } customerId)
            bookings = bookings.Where(b => b.CustomerId == customerId);
        if (filters.ContactPhone is { } phone)
            bookings = bookings.Where(b => b.ContactPhone == phone);

        // Tính thứ tự ưu tiên của mỗi trạng thái.
        var ordered = bookings.Select(b => new
        {
            Booking = b,
            StatusOrder = b.Status == BookingStatus.COMPLETED ? 0
                : b.Status == BookingStatus.CONFIRMED ? 1
                : b.Status == BookingStatus.PENDING ? 2 : 3
        });
        // Bỏ qua các dòng đứng trước hoặc trùng vị trí cursor.
        if (after is { } cursor)
        {
            if (cursor.BookingTime is { } time)
                ordered = ordered.Where(r => r.StatusOrder > cursor.StatusOrder
                    || r.StatusOrder == cursor.StatusOrder && (r.Booking.BookingTime == null
                        || r.Booking.BookingTime > time
                        || r.Booking.BookingTime == time && r.Booking.Id > cursor.Id));
            else
                ordered = ordered.Where(r => r.StatusOrder > cursor.StatusOrder
                    || r.StatusOrder == cursor.StatusOrder && r.Booking.BookingTime == null && r.Booking.Id > cursor.Id);
        }

        // Sắp xếp ổn định rồi tải chi tiết của trang.
        return await ordered.OrderBy(r => r.StatusOrder)
            .ThenBy(r => r.Booking.BookingTime == null)
            .ThenBy(r => r.Booking.BookingTime)
            .ThenBy(r => r.Booking.Id)
            .Take(limit)
            .Select(r => r.Booking)
            .Include(b => b.BookingDetails)
            .ToListAsync(ct);
    }

    // Mở giao dịch, chạy thao tác được truyền vào và xác nhận giao dịch khi hoàn tất.
    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        // Mở giao dịch để mọi bước ghi của thao tác được lưu cùng nhau.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await action(ct);
        // Xác nhận giao dịch sau khi thao tác hoàn tất.
        await transaction.CommitAsync(ct);
        return result;
    }

    // Đưa bản ghi mới vào danh sách chờ lưu.
    public void Add(BookingEntity booking) => db.Bookings.Add(booking);
    // Xóa chi tiết dịch vụ khỏi danh sách được lưu.
    public void RemoveDetail(BookingDetail detail) => db.BookingDetails.Remove(detail);

    // Ghi các thay đổi đang được theo dõi xuống cơ sở dữ liệu.
    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, SchemaName: "operation", TableName: "service_session" })
        {
            throw new BookingDetailInUseException(exception);
        }
    }
}
