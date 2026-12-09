// Định nghĩa kết quả nghiệp vụ và thông tin lỗi dùng chung cho các module.
namespace PetSpa.SharedKernel.Application.Abstractions
{

    public enum ResultStatus
    {
        Success,
        Created,
        NoContent,
        NotFound,
        ValidationFailed,
        TimeError,
        UnActive,
        BadRequest,
        Duplicate,
        Unauthorized,
        Forbidden,
        Conflict,
        ServiceUnavailable,
        Unprocessable,
    }

    public class Result<T>
    {
        public ResultStatus Status { get; }
        public T? Value { get; }
        public IDictionary<string, string[]>? Errors { get; }

        // Khởi tạo kết quả với giá trị và trạng thái xử lý.
        private Result(T? value, ResultStatus status)
        {
            Status = status;
            Value = value;
        }

        // Khởi tạo kết quả với trạng thái và thông tin lỗi.
        private Result(IDictionary<string, string[]> errors, ResultStatus status)
        {
            Status = status;
            Errors = errors;
        }

        // Tạo kết quả thành công kèm dữ liệu trả về.
        public static Result<T> Success(T value) => new(value, ResultStatus.Success);

        // Tạo kết quả chứa dữ liệu của bản ghi vừa tạo.
        public static Result<T> Created(T value) => new(value, ResultStatus.Created);

        // Tạo kết quả thành công với phản hồi rỗng.
        public static Result<T> NoContent() => new(default(T), ResultStatus.NoContent);

        // Tạo kết quả báo không tìm thấy bản ghi.
        public static Result<T> NotFound(string message) =>
            new(new Dictionary<string, string[]> { { "message", [message] } }, ResultStatus.NotFound);

        // Tạo kết quả lỗi cho khoảng thời gian không hợp lệ.
        public static Result<T> TimeError(string message) =>
            new(new Dictionary<string, string[]> { { "message", [message] } }, ResultStatus.TimeError);

        // Tạo kết quả lỗi kiểm tra dữ liệu đầu vào.
        public static Result<T> ValidationFailed(IDictionary<string, string[]> errors) =>
            new(errors, ResultStatus.ValidationFailed);

        // Tạo kết quả báo hồ sơ đang không hoạt động.
        public static Result<T> UnActive(string key, string message) =>
            new(new Dictionary<string, string[]> { { key, [message] } }, ResultStatus.UnActive);

        // Tạo kết quả từ chối dữ liệu đầu vào.
        public static Result<T> BadRequest(string key, string message) =>
            new(new Dictionary<string, string[]> { { key, [message] } }, ResultStatus.BadRequest);

        // Tạo kết quả báo giá trị bị trùng.
        public static Result<T> Duplicate(string key, string message) =>
            new(new Dictionary<string, string[]> { { key, [message] } }, ResultStatus.Duplicate);

        // Tạo kết quả yêu cầu xác thực tài khoản.
        public static Result<T> Unauthorized(string message) =>
            new(new Dictionary<string, string[]> { { "message", [message] } }, ResultStatus.Unauthorized);

        // Tạo kết quả từ chối thao tác do thiếu quyền.
        public static Result<T> Forbidden(string message) =>
            new(new Dictionary<string, string[]> { { "message", [message] } }, ResultStatus.Forbidden);

        // Tạo kết quả từ chối thao tác do thiếu quyền.
        public static Result<T> Forbidden(string key, string message) =>
            new(new Dictionary<string, string[]> { { key, [message] } }, ResultStatus.Forbidden);

        // Tạo kết quả báo xung đột dữ liệu hoặc trạng thái.
        public static Result<T> Conflict(string message) =>
            new(new Dictionary<string, string[]> { { "message", [message] } }, ResultStatus.Conflict);

        // Tạo kết quả báo xung đột dữ liệu hoặc trạng thái.
        public static Result<T> Conflict(string key, string message) =>
            new(new Dictionary<string, string[]> { { key, [message] } }, ResultStatus.Conflict);

        // Tạo kết quả dữ liệu đúng cấu trúc nhưng vi phạm quy tắc nghiệp vụ (HTTP 422).
        public static Result<T> Unprocessable(IDictionary<string, string[]> errors) =>
            new(errors, ResultStatus.Unprocessable);

        // Tạo kết quả báo lỗi ghi tạm thời, thao tác đã được hoàn tác.
        public static Result<T> ServiceUnavailable(string message) =>
            new(new Dictionary<string, string[]> { { "message", [message] } }, ResultStatus.ServiceUnavailable);
        
    }
}
