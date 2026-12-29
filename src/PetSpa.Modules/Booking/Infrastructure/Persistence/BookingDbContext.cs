// Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module đặt lịch.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Booking.Domain.Entities;
using BookingEntity = PetSpa.Modules.Booking.Domain.Entities.Booking;

namespace PetSpa.Modules.Booking.Infrastructure.Persistence;

internal class BookingDbContext : DbContext
{
    // Khởi tạo DbContext với cấu hình được cung cấp.
    public BookingDbContext(DbContextOptions<BookingDbContext> options) : base(options)
    {
    }
    public DbSet<BookingEntity> Bookings => Set<BookingEntity>();
    public DbSet<BookingDetail> BookingDetails => Set<BookingDetail>();

    // Cấu hình mô hình dữ liệu của DbContext.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Dùng schema booking cho các bảng đặt lịch.
        modelBuilder.HasDefaultSchema("booking");
        // Áp dụng cấu hình ánh xạ của các thực thể thuộc module.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);
    }
}
