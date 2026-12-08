// Định nghĩa kết quả nghiệp vụ danh mục dịch vụ và lỗi tương ứng.
namespace PetSpa.Modules.Resource.Application.Dtos;

public enum ResourceResultStatus
{
    Success,
    NotFound,
    ValidationFailed,
    Conflict
}

public sealed record ResourceResult<T>(
    ResourceResultStatus Status,
    T? Value = default,
    string? Message = null,
    IDictionary<string, string[]>? Errors = null)
{
    // Tạo kết quả thành công kèm dữ liệu trả về.
    public static ResourceResult<T> Success(T value) => new(ResourceResultStatus.Success, value);
    // Tạo kết quả báo không tìm thấy bản ghi.
    public static ResourceResult<T> NotFound(string message) => new(ResourceResultStatus.NotFound, Message: message);
    // Tạo kết quả báo xung đột dữ liệu hoặc trạng thái.
    public static ResourceResult<T> Conflict(string message) => new(ResourceResultStatus.Conflict, Message: message);
    // Tạo kết quả kèm lỗi kiểm tra theo từng trường.
    public static ResourceResult<T> Invalid(IDictionary<string, string[]> errors)
        => new(ResourceResultStatus.ValidationFailed, Errors: errors);
}
