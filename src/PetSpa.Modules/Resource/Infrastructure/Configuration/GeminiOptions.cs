// Định nghĩa cấu hình gọi Gemini API. Khóa để trống thì chỉ tính năng gợi ý dịch vụ không khả dụng.
namespace PetSpa.Modules.Resource.Infrastructure.Configuration;

internal sealed class GeminiOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    // Mức hỗ trợ tùy model: gemini-3.8-flash không nhận "minimal".
    public string ThinkingLevel { get; set; } = "minimal";
    public int TimeoutSeconds { get; set; } = 15;
}
