// Triển khai các thao tác truy vấn và ghi dữ liệu tùy chọn dịch vụ qua EF Core.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Infrastructure.Persistence.Repositories;

internal class ServiceOptionRepository(ResourceDbContext db) : IServiceOptionRepository
{
    // Đọc danh sách tùy chọn dịch vụ.
    public async Task<IReadOnlyList<ServiceOption>> ListAsync(
        long serviceId, CancellationToken ct, bool activeOnly = false, Species? species = null, decimal? weight = null)
    {
        // Chọn tập tùy chọn có thể đặt hoặc toàn bộ tùy chọn theo yêu cầu.
        var query = (activeOnly ? db.BookableServiceOptions : db.ServiceOptions).AsNoTracking();
        // Áp dụng bộ lọc dịch vụ, loài và khoảng cân nặng.
        query = query.Where(o => o.ServiceId == serviceId);
        if (species is { } selectedSpecies)
            query = query.Where(o => o.Species == selectedSpecies);
        query = FitWeight(query, weight);

        // Sắp xếp các tùy chọn trước khi trả kết quả.
        return await query.OrderBy(o => o.Species).ThenBy(o => o.MinWeight).ThenBy(o => o.Id).ToListAsync(ct);
    }

    // Đọc mọi tùy chọn đặt được cho loài và cân nặng, kèm dịch vụ của từng tùy chọn.
    public async Task<IReadOnlyList<ServiceOption>> ListBookableAsync(Species species, decimal? weight, CancellationToken ct)
        => await FitWeight(db.BookableServiceOptions.AsNoTracking().Where(o => o.Species == species), weight)
            .Include(o => o.Service)
            .OrderBy(o => o.Service.ServiceName).ThenBy(o => o.MinWeight).ThenBy(o => o.Id)
            .ToListAsync(ct);

    // Giữ các tùy chọn có khoảng cân nặng chứa cân nặng của thú cưng; chưa biết cân nặng thì không lọc.
    private static IQueryable<ServiceOption> FitWeight(IQueryable<ServiceOption> query, decimal? weight)
        => weight is { } petWeight
            ? query.Where(o => (o.MinWeight == null || o.MinWeight <= petWeight) &&
                (o.MaxWeight == null || o.MaxWeight >= petWeight))
            : query;

    // Đọc tùy chọn dịch vụ theo mã và trả kết quả tìm thấy.
    public Task<ServiceOption?> GetByIdAsync(long id, CancellationToken ct)
        => db.ServiceOptions.FirstOrDefaultAsync(o => o.Id == id, ct);

    // Đưa bản ghi mới vào danh sách chờ lưu.
    public void Add(ServiceOption option) => db.ServiceOptions.Add(option);

    // Lưu thay đổi vào cơ sở dữ liệu.
    public async Task SaveChangesAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
