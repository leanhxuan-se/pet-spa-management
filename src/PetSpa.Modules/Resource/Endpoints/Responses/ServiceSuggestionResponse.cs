// Định nghĩa danh sách tùy chọn dịch vụ được gợi ý trả về cho client.
namespace PetSpa.Modules.Resource.Endpoints.Responses;

public sealed record ServiceSuggestionListResponse(IReadOnlyList<ServiceSuggestionResponse> Items);

public sealed record ServiceSuggestionResponse(
    long OptionId, long ServiceId, string ServiceName, string? Description, decimal? MinWeight, decimal? MaxWeight,
    int DurationMinutes, decimal UnitPrice, string Reason);
