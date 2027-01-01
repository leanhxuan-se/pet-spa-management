// Triển khai các thao tác truy vấn và ghi dữ liệu danh mục dịch vụ qua EF Core.
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Infrastructure.Persistence.Repositories;

internal class CategoryRepository(ResourceDbContext db) : ICategoryRepository
{
    // Đọc danh sách danh mục dịch vụ.
    public async Task<IReadOnlyList<Category>> ListAsync(CancellationToken ct, PageWindow? window = null)
        => await db.Categories.AsNoTracking()
            .OrderBy(c => c.Name).ThenBy(c => c.Id).ApplyWindow(window).ToListAsync(ct);

    // Đọc danh mục dịch vụ theo mã và trả kết quả tìm thấy.
    public Task<Category?> GetByIdAsync(long id, CancellationToken ct)
        => db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);

    // Kiểm tra tên đã tồn tại.
    public Task<bool> NameExistsAsync(string name, long? exceptId, CancellationToken ct)
        => db.Categories.AnyAsync(c => c.Name == name && (!exceptId.HasValue || c.Id != exceptId.Value), ct);

    // Đưa bản ghi mới vào danh sách chờ lưu.
    public void Add(Category category) => db.Categories.Add(category);

    // Thử lưu thay đổi vào cơ sở dữ liệu.
    public async Task<bool> TrySaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_category_name" })
        {
            return false;
        }
    }
}
