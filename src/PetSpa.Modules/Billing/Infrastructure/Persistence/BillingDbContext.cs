// Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module thanh toán.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Billing.Domain.Entities;

namespace PetSpa.Modules.Billing.Infrastructure.Persistence;

internal class BillingDbContext : DbContext
{
    // Khởi tạo DbContext với cấu hình được cung cấp.
    public BillingDbContext(DbContextOptions<BillingDbContext> options) : base(options)
    {
    }
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<Payment> Payments => Set<Payment>();

    // Cấu hình mô hình dữ liệu của DbContext.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Dùng schema billing cho các bảng của module để tách tên với các module khác.
        modelBuilder.HasDefaultSchema("billing");
        // Áp dụng cấu hình ánh xạ của các thực thể thanh toán.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillingDbContext).Assembly);
    }
}
