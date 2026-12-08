// Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module vận hành.
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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

    // Mở giao dịch và giữ khóa dùng chung cho các thao tác ghi lịch vận hành.
    internal async Task<IDbContextTransaction> BeginScheduleWriteAsync(CancellationToken ct)
    {
        const long scheduleLockKey = 557032943960932458L;
        var transaction = await Database.BeginTransactionAsync(ct);
        try
        {
            // Giữ việc kiểm tra phòng, phiên và phân công nhất quán giữa các yêu cầu ghi đồng thời.
            await Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({scheduleLockKey})", ct);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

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
