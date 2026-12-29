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

    // Khóa hàng trong giao dịch đang mở, giữ đến khi giao dịch kết thúc (D-28). Khóa trước, đọc dữ liệu sau.
    // Mọi thao tác khóa theo cùng thứ tự phiên, phòng, nhân viên và theo mã tăng dần, để không chờ vòng tròn lẫn nhau.
    internal Task LockSessionAsync(long id, CancellationToken ct)
        => Database.ExecuteSqlAsync($"SELECT id FROM operation.service_session WHERE id = {id} FOR UPDATE", ct);

    internal Task LockRoomAsync(long id, CancellationToken ct)
        => Database.ExecuteSqlAsync($"SELECT id FROM operation.room WHERE id = {id} FOR UPDATE", ct);

    internal Task LockStaffAsync(long[] ids, CancellationToken ct)
        => Database.ExecuteSqlAsync($"SELECT id FROM operation.staff WHERE id = ANY({ids}) ORDER BY id FOR UPDATE", ct);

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
