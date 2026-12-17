// Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module vận hành.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Operation.Domain.Entities;

namespace PetSpa.Modules.Operation.Infrastructure.Persistence;

internal class OperationDbContext: DbContext
{
    // Khởi tạo DbContext với cấu hình được cung cấp.
    public OperationDbContext(DbContextOptions<OperationDbContext> options) : base(options)
    {
    }
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<ServiceSession> ServiceSessions => Set<ServiceSession>();
    public DbSet<Staff> Staffs => Set<Staff>();
    public DbSet<StaffAssignment> StaffAssignments=> Set<StaffAssignment>();
    public DbSet<StaffNotification> StaffNotifications => Set<StaffNotification>();
    public DbSet<StaffShift> StaffShifts => Set<StaffShift>();

    // Cấu hình mô hình dữ liệu của DbContext.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Dùng schema operation cho các bảng vận hành.
        modelBuilder.HasDefaultSchema("operation");
        // Áp dụng cấu hình bảng và cột của các thực thể trong module.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OperationDbContext).Assembly);
    }
}
