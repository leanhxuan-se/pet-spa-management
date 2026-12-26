// Định nghĩa dữ liệu một tùy chọn dịch vụ được gợi ý kèm lý do.
namespace PetSpa.Modules.Resource.Application.Dtos;

internal sealed record ServiceSuggestionDto(
    long OptionId,
    long ServiceId,
    string ServiceName,
    string? Description,
    decimal? MinWeight,
    decimal? MaxWeight,
    int DurationMinutes,
    decimal UnitPrice,
    string Reason);
