// Khai báo cách hỏi mô hình AI để chọn tùy chọn dịch vụ phù hợp với nhu cầu của khách.
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Application.Abstractions;

internal interface IServiceSuggestionModel
{
    // Trả các lựa chọn theo thứ tự ưu tiên; null khi mô hình không khả dụng hoặc trả lời không hợp lệ.
    Task<IReadOnlyList<SuggestedOption>?> SuggestAsync(SuggestionPrompt prompt, CancellationToken ct);
}

internal sealed record SuggestionPrompt(
    string Description, Species Species, decimal? Weight, int MaxSuggestions, IReadOnlyList<ServiceOption> Candidates);

internal sealed record SuggestedOption(long OptionId, string Reason);
