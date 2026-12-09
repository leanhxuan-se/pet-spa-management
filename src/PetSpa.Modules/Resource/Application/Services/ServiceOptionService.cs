// Xử lý quản lý giá, thời lượng và điều kiện áp dụng của tùy chọn dịch vụ.
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Application.Services;

public class ServiceOptionService(IServiceOptionRepository repository, IServiceRepository services)
{
    private const string OptionNotFound = "Không tìm thấy tùy chọn dịch vụ.";

    // Chuyển dữ liệu tùy chọn dịch vụ sang DTO cho tầng gọi.
    private static ServiceOptionDto ToDto(ServiceOption option)
        => new(option.Id, option.ServiceId, option.Species, option.MinWeight, option.MaxWeight,
            option.DurationMinutes, option.UnitPrice, option.Status);

    // Đọc danh sách tùy chọn dịch vụ.
    public async Task<ResourceResult<IReadOnlyList<ServiceOptionDto>>> ListAsync(
        long serviceId, CancellationToken ct, bool activeOnly = false, Species? species = null, decimal? weight = null)
    {
        // Kiểm tra loài và cân nặng dùng để lọc.
        var errors = new Dictionary<string, string[]>();
        if (species is { } selectedSpecies && !Enum.IsDefined(selectedSpecies))
            errors["Species"] = ["Loài thú cưng không hợp lệ."];
        if (weight < 0)
            errors["Weight"] = ["Cân nặng không được âm."];
        if (errors.Count > 0)
            return ResourceResult<IReadOnlyList<ServiceOptionDto>>.Invalid(errors);

        // Kiểm tra dịch vụ cha ở đường dẫn.
        if (await services.GetByIdAsync(serviceId, ct) is null)
            return ResourceResult<IReadOnlyList<ServiceOptionDto>>.NotFound("Không tìm thấy dịch vụ.");

        // 1. Lấy thông tin tùy chọn dịch vụ.
        var options = await repository.ListAsync(serviceId, ct, activeOnly, species, weight);
        // 2. Trả kết quả xử lý.
        return ResourceResult<IReadOnlyList<ServiceOptionDto>>.Success(options.Select(ToDto).ToList());
    }

    // Đọc tùy chọn thuộc dịch vụ ở đường dẫn.
    public async Task<ResourceResult<ServiceOptionDto>> GetByIdAsync(long serviceId, long id, CancellationToken ct)
        => await FindAsync(serviceId, id, ct) is { } option
            ? ResourceResult<ServiceOptionDto>.Success(ToDto(option))
            : ResourceResult<ServiceOptionDto>.NotFound(OptionNotFound);

    // Tạo và lưu tùy chọn cho dịch vụ ở đường dẫn.
    public async Task<ResourceResult<ServiceOptionDto>> CreateAsync(
        long serviceId, CreateServiceOptionRequest request, CancellationToken ct)
    {
        // Dữ liệu gửi lên đã được kiểm tra ở endpoint bằng validator của request.
        if (await services.GetByIdAsync(serviceId, ct) is null)
            return ResourceResult<ServiceOptionDto>.NotFound("Không tìm thấy dịch vụ.");

        var option = new ServiceOption
        {
            ServiceId = serviceId, Species = request.Species, MinWeight = request.MinWeight, MaxWeight = request.MaxWeight,
            DurationMinutes = request.DurationMinutes, UnitPrice = request.UnitPrice, Status = request.Status
        };
        repository.Add(option);
        await repository.SaveChangesAsync(ct);
        return ResourceResult<ServiceOptionDto>.Success(ToDto(option));
    }

    // Cập nhật các trường được gửi cho tùy chọn; trường không gửi giữ nguyên giá trị.
    public async Task<ResourceResult<ServiceOptionDto>> UpdateAsync(
        long serviceId, long id, UpdateServiceOptionRequest request, CancellationToken ct)
    {
        // Dữ liệu gửi lên đã được kiểm tra ở endpoint bằng validator của request.
        var option = await FindAsync(serviceId, id, ct);
        if (option is null)
            return ResourceResult<ServiceOptionDto>.NotFound(OptionNotFound);

        // Kiểm tra khoảng cân nặng sau khi ghép với giá trị đang lưu.
        var minWeight = request.HasMinWeight ? request.MinWeight : option.MinWeight;
        var maxWeight = request.HasMaxWeight ? request.MaxWeight : option.MaxWeight;
        if (minWeight is not null && maxWeight is not null && maxWeight < minWeight)
            return ResourceResult<ServiceOptionDto>.Invalid(new Dictionary<string, string[]>
            {
                ["MaxWeight"] = ["Cân nặng tối đa phải lớn hơn hoặc bằng cân nặng tối thiểu."]
            });

        option.Species = request.Species ?? option.Species;
        option.MinWeight = minWeight;
        option.MaxWeight = maxWeight;
        option.DurationMinutes = request.DurationMinutes ?? option.DurationMinutes;
        option.UnitPrice = request.UnitPrice ?? option.UnitPrice;
        option.Status = request.Status ?? option.Status;
        option.UpdatedAt = DateTime.UtcNow;
        await repository.SaveChangesAsync(ct);
        return ResourceResult<ServiceOptionDto>.Success(ToDto(option));
    }

    // Chuyển tùy chọn thuộc dịch vụ ở đường dẫn sang không hoạt động.
    public async Task<ResourceResult<bool>> DeleteAsync(long serviceId, long id, CancellationToken ct)
    {
        var option = await FindAsync(serviceId, id, ct);
        if (option is null)
            return ResourceResult<bool>.NotFound(OptionNotFound);

        option.Status = ResourceStatus.INACTIVE;
        option.UpdatedAt = DateTime.UtcNow;
        await repository.SaveChangesAsync(ct);
        return ResourceResult<bool>.Success(true);
    }

    // Tùy chọn của dịch vụ khác được coi như không tồn tại dưới đường dẫn này.
    private async Task<ServiceOption?> FindAsync(long serviceId, long id, CancellationToken ct)
        => await repository.GetByIdAsync(id, ct) is { } option && option.ServiceId == serviceId ? option : null;
}
