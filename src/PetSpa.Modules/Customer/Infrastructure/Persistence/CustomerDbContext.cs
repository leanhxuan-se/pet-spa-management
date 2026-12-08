// Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module khách hàng và thú cưng.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Customer.Domain.Entities;

using CustomerTable = PetSpa.Modules.Customer.Domain.Entities.Customer;

namespace PetSpa.Modules.Customer.Infrastructure.Persistence;

internal class CustomerDbContext : DbContext
{
    // Khởi tạo DbContext với cấu hình được cung cấp.
    public CustomerDbContext(DbContextOptions<CustomerDbContext> options) : base(options)
    {
    }
    public DbSet<CustomerTable> Customers => Set<CustomerTable>();
    public DbSet<Pet> Pets => Set<Pet>();
    // Cấu hình mô hình dữ liệu của DbContext.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Dùng schema customer cho các bảng khách hàng và thú cưng.
        modelBuilder.HasDefaultSchema("customer");
        // Áp dụng cấu hình bảng và cột của các thực thể trong module.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomerDbContext).Assembly);
    }
}
