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

public sealed class BookingRepository(BookingDbContext db) : IBookingRepository
{
    // Đọc lịch hẹn theo mã và trả kết quả tìm thấy.
    public Task<BookingEntity?> GetByIdAsync(long id, CancellationToken ct)
        => db.Bookings.AsNoTracking().Include(b => b.BookingDetails).SingleOrDefaultAsync(b => b.Id == id, ct);

    // Khóa dòng lịch hẹn rồi tải chi tiết mới nhất để cập nhật.
    public async Task<BookingEntity?> GetForUpdateAsync(long id, CancellationToken ct)
    {
        // Yêu cầu một giao dịch đang hoạt động trước khi lấy khóa.
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Booking updates require a database transaction.");

        // Lấy khóa trước khi đọc các dòng chi tiết để nhìn thấy trạng thái vừa được commit.
        var lockedIds = await db.Database.SqlQuery<long>(
            $"""SELECT id AS "Value" FROM booking.booking WHERE id = {id} FOR UPDATE""").ToListAsync(ct);
        if (lockedIds.Count == 0)
            return null;

        // Xóa dữ liệu đã theo dõi rồi tải lại lịch và chi tiết sau khi có khóa.
        db.ChangeTracker.Clear();
        return await db.Bookings.Include(b => b.BookingDetails).SingleAsync(b => b.Id == id, ct);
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
                : b.Status == BookingStatus.PAID ? 2
                : b.Status == BookingStatus.PENDING ? 3 : 4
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
        // Mở giao dịch để thao tác có thể giữ khóa đến cuối quá trình ghi.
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
