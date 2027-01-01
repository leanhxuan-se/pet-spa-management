// Định nghĩa danh sách tùy chọn dịch vụ được gợi ý trả về cho client.
namespace PetSpa.Modules.Resource.Endpoints.Responses;

internal sealed record ServiceSuggestionListResponse(IReadOnlyList<ServiceSuggestionResponse> Items);

internal sealed record ServiceSuggestionResponse(
    long OptionId, long ServiceId, string ServiceName, string? Description, decimal? MinWeight, decimal? MaxWeight,
    int DurationMinutes, decimal UnitPrice, string Reason);
