// Xử lý gợi ý dịch vụ theo mô tả nhu cầu của khách bằng mô hình AI (D-27).
using PetSpa.Modules.Resource.Application.Abstractions;
using PetSpa.Modules.Resource.Application.Dtos;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.SharedKernel.Application.Abstractions;

namespace PetSpa.Modules.Resource.Application.Services;

internal sealed class ServiceSuggestionService(IServiceOptionRepository options, IServiceSuggestionModel model)
{
    internal const int MaxSuggestions = 5;

    // Gợi ý các tùy chọn đang bán, khớp loài và cân nặng của thú cưng.
    public async Task<Result<IReadOnlyList<ServiceSuggestionDto>>> SuggestAsync(
        SuggestServicesRequest request, CancellationToken ct)
    {
        // Dữ liệu gửi lên đã được kiểm tra ở endpoint bằng validator của request.
        // 1. Đọc các tùy chọn đặt được; không có thì không cần hỏi mô hình.
        var species = request.Species!.Value;
        var candidates = await options.ListBookableAsync(species, request.Weight, ct);
        if (candidates.Count == 0)
            return Result<IReadOnlyList<ServiceSuggestionDto>>.Success([]);

        // 2. Hỏi mô hình.
        var suggestions = await model.SuggestAsync(
            new SuggestionPrompt(request.Description!.Trim(), species, request.Weight, MaxSuggestions, candidates), ct);
        if (suggestions is null)
            return Result<IReadOnlyList<ServiceSuggestionDto>>.ServiceUnavailable(
                "Tạm thời chưa gợi ý được dịch vụ. Vui lòng thử lại sau hoặc chọn từ danh mục.");

        // 3. Mô hình có thể trả mã sai hoặc trùng: chỉ giữ mã có trong danh sách ứng viên.
        // Tên, giá và thời lượng luôn lấy từ database.
        var byId = candidates.ToDictionary(option => option.Id);
        var items = suggestions
            .Where(suggestion => byId.ContainsKey(suggestion.OptionId))
            .DistinctBy(suggestion => suggestion.OptionId)
            .Take(MaxSuggestions)
            .Select(suggestion =>
            {
                var option = byId[suggestion.OptionId];
                return new ServiceSuggestionDto(
                    option.Id, option.ServiceId, option.Service.ServiceName, option.Service.Description,
                    option.MinWeight, option.MaxWeight, option.DurationMinutes, option.UnitPrice, suggestion.Reason);
            })
            .ToList();
        return Result<IReadOnlyList<ServiceSuggestionDto>>.Success(items);
    }
}
