// Khai báo truy vấn tùy chọn có thể đặt và mô tả dùng cho lịch hẹn đã tạo.
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Contracts;

public interface IResourceModule
{
    // Chỉ cho phép đặt tùy chọn khi tùy chọn, dịch vụ và danh mục đều hoạt động.
    Task<IReadOnlyList<BookableServiceOption>> GetActiveServiceOptionsAsync(
        IReadOnlyCollection<long> ids, CancellationToken ct);

    // Đọc cả tùy chọn đã ngừng hoạt động để hiển thị lịch hẹn cũ.
    Task<IReadOnlyList<ServiceOptionDescription>> GetServiceOptionDescriptionsAsync(
        IReadOnlyCollection<long> ids, CancellationToken ct);
}

public sealed record BookableServiceOption(long Id, decimal UnitPrice)
{
    public int DurationMinutes { get; init; }
    public string? Species { get; init; }
    public decimal? MinWeight { get; init; }
    public decimal? MaxWeight { get; init; }
}

public sealed record ServiceOptionDescription(
    long Id,
    string ServiceName,
    string? Description,
    string Species,
    decimal? MinWeight,
    decimal? MaxWeight,
    int DurationMinutes);
