// Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module danh mục dịch vụ.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Infrastructure.Persistence;

internal class ResourceDbContext: DbContext
{
    // Khởi tạo DbContext với cấu hình được cung cấp.
    public ResourceDbContext(DbContextOptions<ResourceDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceOption> ServiceOptions => Set<ServiceOption>();

    internal IQueryable<ServiceOption> BookableServiceOptions => ServiceOptions.Where(option =>
        option.Status == ResourceStatus.ACTIVE &&
        option.Service.Status == ResourceStatus.ACTIVE &&
        option.Service.Category.Status == ResourceStatus.ACTIVE);

    // Chọn schema resource và nạp cấu hình ánh xạ các bảng danh mục.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Dùng schema resource cho các bảng danh mục dịch vụ.
        modelBuilder.HasDefaultSchema("resource");
        // Áp dụng cấu hình ánh xạ của các thực thể thuộc module.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ResourceDbContext).Assembly);
    }
}
