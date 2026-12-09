// Triển khai các thao tác truy vấn và ghi dữ liệu tùy chọn dịch vụ qua EF Core.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Domain;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Infrastructure.Persistence.Repositories;

public class ServiceOptionRepository(ResourceDbContext db) : IServiceOptionRepository
{
    // Đọc danh sách tùy chọn dịch vụ.
    public async Task<IReadOnlyList<ServiceOption>> ListAsync(
        long? serviceId, CancellationToken ct, bool activeOnly = false, Species? species = null, decimal? weight = null,
        PageWindow? window = null)
    {
        // Chọn tập tùy chọn có thể đặt hoặc toàn bộ tùy chọn theo yêu cầu.
        var query = (activeOnly ? db.BookableServiceOptions : db.ServiceOptions).AsNoTracking();
        // Áp dụng bộ lọc dịch vụ, loài và khoảng cân nặng.
        if (serviceId is { } selectedService)
            query = query.Where(o => o.ServiceId == selectedService);
        if (species is { } selectedSpecies)
            query = query.Where(o => o.Species == selectedSpecies);
        if (weight is { } petWeight)
            query = query.Where(o => (o.MinWeight == null || o.MinWeight <= petWeight) &&
                (o.MaxWeight == null || o.MaxWeight >= petWeight));

        // Sắp xếp các tùy chọn trước khi trả kết quả.
        return await query.OrderBy(o => o.Species).ThenBy(o => o.MinWeight).ThenBy(o => o.Id).ApplyWindow(window).ToListAsync(ct);
    }

    // Đọc tùy chọn dịch vụ theo mã và trả kết quả tìm thấy.
    public Task<ServiceOption?> GetByIdAsync(long id, CancellationToken ct)
        => db.ServiceOptions.FirstOrDefaultAsync(o => o.Id == id, ct);

    // Đưa bản ghi mới vào danh sách chờ lưu.
    public void Add(ServiceOption option) => db.ServiceOptions.Add(option);

    // Lưu thay đổi vào cơ sở dữ liệu.
    public async Task SaveChangesAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
