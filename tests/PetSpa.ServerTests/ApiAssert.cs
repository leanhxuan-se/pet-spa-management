using System.Text.Json;

namespace PetSpa.ServerTests;

// Các hàm kiểm tra và đọc JSON dùng chung cho kịch bản server.
internal static class ApiAssert
{
    internal static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    // Kiểm tra phản hồi lỗi theo định dạng ProblemDetails chung: status, code và traceId.
    internal static void RequireProblem(JsonElement problem, int status, string code, string scenario)
    {
        Require(problem.ValueKind == JsonValueKind.Object &&
            problem.TryGetProperty("status", out var actualStatus) && actualStatus.GetInt32() == status &&
            problem.TryGetProperty("code", out var actualCode) && actualCode.GetString() == code &&
            problem.TryGetProperty("detail", out var detail) && !string.IsNullOrEmpty(detail.GetString()) &&
            problem.TryGetProperty("traceId", out var traceId) && !string.IsNullOrEmpty(traceId.GetString()),
            $"{scenario}: expected ProblemDetails with detail, status {status} and code {code}, got {problem}.");
    }

    internal static long Id(JsonElement row) => row.GetProperty("id").GetInt64();

    // Danh sách có thể là mảng hoặc trang { items, nextCursor }.
    internal static bool ContainsId(JsonElement list, long id)
        => (list.ValueKind == JsonValueKind.Object ? list.GetProperty("items") : list).EnumerateArray().Any(row => Id(row) == id);

    internal static JsonElement Detail(JsonElement booking, long optionId) => booking.GetProperty("services").EnumerateArray()
        .Single(detail => detail.GetProperty("serviceOptionId").GetInt64() == optionId);

    internal static string Range(DateTime from, DateTime to) => $"?startTime={from:O}&endTime={to:O}";
}
