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
        // 1. Kiểm tra loài và cân nặng dùng để lọc.
        var errors = new Dictionary<string, string[]>();
        if (species.HasValue && !Enum.IsDefined(species.Value))
            errors["Species"] = ["Loài thú cưng không hợp lệ."];
        if (weight.HasValue && weight.Value < 0)
            errors["Weight"] = ["Cân nặng không được âm."];
        if (errors.Count > 0)
            return ResourceResult<IReadOnlyList<ServiceOptionDto>>.Invalid(errors);

        // 2. Dịch vụ cha ở đường dẫn phải tồn tại.
        if (await services.GetByIdAsync(serviceId, ct) is null)
            return ResourceResult<IReadOnlyList<ServiceOptionDto>>.NotFound("Không tìm thấy dịch vụ.");

        // 3. Lấy danh sách tùy chọn và chuyển sang DTO.
        var options = await repository.ListAsync(serviceId, ct, activeOnly, species, weight);
        return ResourceResult<IReadOnlyList<ServiceOptionDto>>.Success(options.Select(ToDto).ToList());
    }

    // Đọc tùy chọn thuộc dịch vụ ở đường dẫn.
    public async Task<ResourceResult<ServiceOptionDto>> GetByIdAsync(long serviceId, long id, CancellationToken ct)
    {
        var option = await FindAsync(serviceId, id, ct);
        if (option is null)
            return ResourceResult<ServiceOptionDto>.NotFound(OptionNotFound);
        return ResourceResult<ServiceOptionDto>.Success(ToDto(option));
    }

    // Tạo và lưu tùy chọn cho dịch vụ ở đường dẫn.
    public async Task<ResourceResult<ServiceOptionDto>> CreateAsync(
        long serviceId, CreateServiceOptionRequest request, CancellationToken ct)
    {
        // Dữ liệu gửi lên đã được kiểm tra ở endpoint bằng validator của request.
        // 1. Dịch vụ cha phải tồn tại.
        if (await services.GetByIdAsync(serviceId, ct) is null)
            return ResourceResult<ServiceOptionDto>.NotFound("Không tìm thấy dịch vụ.");

        // 2. Tạo tùy chọn và lưu.
        var option = new ServiceOption
        {
            ServiceId = serviceId,
            Species = request.Species,
            MinWeight = request.MinWeight,
            MaxWeight = request.MaxWeight,
            DurationMinutes = request.DurationMinutes,
            UnitPrice = request.UnitPrice,
            Status = request.Status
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
        // 1. Tìm tùy chọn thuộc đúng dịch vụ ở đường dẫn.
        var option = await FindAsync(serviceId, id, ct);
        if (option is null)
            return ResourceResult<ServiceOptionDto>.NotFound(OptionNotFound);

        // 2. Ghép khoảng cân nặng mới với giá trị đang lưu rồi kiểm tra tối đa >= tối thiểu.
        //    Dùng cờ HasMinWeight/HasMaxWeight vì client được gửi null để bỏ giới hạn cân nặng.
        var minWeight = request.HasMinWeight ? request.MinWeight : option.MinWeight;
        var maxWeight = request.HasMaxWeight ? request.MaxWeight : option.MaxWeight;
        if (minWeight is not null && maxWeight is not null && maxWeight < minWeight)
            return ResourceResult<ServiceOptionDto>.Invalid(new Dictionary<string, string[]>
            {
                ["MaxWeight"] = ["Cân nặng tối đa phải lớn hơn hoặc bằng cân nặng tối thiểu."]
            });

        // 3. Áp dụng các trường được gửi và lưu.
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

    // Tìm tùy chọn theo mã; tùy chọn của dịch vụ khác được coi như không tồn tại dưới đường dẫn này.
    private async Task<ServiceOption?> FindAsync(long serviceId, long id, CancellationToken ct)
    {
        var option = await repository.GetByIdAsync(id, ct);
        if (option is null || option.ServiceId != serviceId)
            return null;
        return option;
    }
}
