// Triển khai các thao tác truy vấn và ghi dữ liệu dịch vụ qua EF Core.
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Infrastructure.Persistence.Repositories;

internal class ServiceRepository(ResourceDbContext db) : IServiceRepository
{
    // Đọc danh sách dịch vụ.
    public async Task<IReadOnlyList<Service>> ListAsync(
        long? categoryId, string? keyword, CancellationToken ct, bool activeOnly = false, PageWindow? window = null)
    {
        // 1. Tạo truy vấn dữ liệu ban đầu.
        var query = db.Services.AsNoTracking();
        // 2. Lọc theo danh mục nếu được chọn.
        if (categoryId.HasValue)
            query = query.Where(s => s.CategoryId == categoryId.Value);
        if (activeOnly)
            query = query.Where(s => s.Status == ResourceStatus.ACTIVE && s.Category.Status == ResourceStatus.ACTIVE);
        // 3. Lọc theo từ khóa nếu có.
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var escaped = keyword.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            query = query.Where(s => EF.Functions.ILike(s.ServiceName, $"%{escaped}%", "\\"));
        }

        // Sắp xếp theo tên trước khi trả kết quả.
        return await query.OrderBy(s => s.ServiceName).ThenBy(s => s.Id).ApplyWindow(window).ToListAsync(ct);
    }

    // Đọc dịch vụ theo mã và trả kết quả tìm thấy.
    public Task<Service?> GetByIdAsync(long id, CancellationToken ct)
        => db.Services.FirstOrDefaultAsync(s => s.Id == id, ct);

    // Kiểm tra tên đã tồn tại.
    public Task<bool> NameExistsAsync(long categoryId, string name, long? exceptId, CancellationToken ct)
        => db.Services.AnyAsync(s => s.CategoryId == categoryId && s.ServiceName == name &&
            (!exceptId.HasValue || s.Id != exceptId.Value), ct);

    // Đưa bản ghi mới vào danh sách chờ lưu.
    public void Add(Service service) => db.Services.Add(service);

    // Thử lưu thay đổi vào cơ sở dữ liệu.
    public async Task<bool> TrySaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_service_category_id_service_name" })
        {
            return false;
        }
    }

    // Lưu thay đổi vào cơ sở dữ liệu.
    public async Task SaveChangesAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
