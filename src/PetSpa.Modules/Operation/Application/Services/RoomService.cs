// Xử lý quản lý phòng và tra tình trạng sử dụng theo thời gian.
using System.Security.Claims;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Operation.Application.Services
{
    internal class RoomService(IRoomRepository roomRepository)
    {
        // Khớp độ dài cột trong RoomConfiguration.
        private const int RoomNameMaxLength = 100;
        private const int RoomTypeMaxLength = 50;

        // Lấy danh sách phòng theo quyền điều phối vận hành.
        public async Task<Result<CursorPage<RoomResponse>>> GetAllRoom(
            PageWindow window, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            if (!currentUser.CanManageOperations())
                return Result<CursorPage<RoomResponse>>.Forbidden("Chỉ lễ tân và quản lý mới có quyền xem thông tin phòng.");

            var rooms = await roomRepository.GetPageAsync(window, ct);
            return Result<CursorPage<RoomResponse>>.Success(CursorPaging.ToPage(rooms, window));
        }

        // Đọc một phòng theo mã.
        public async Task<Result<RoomResponse>> GetRoom(long id, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            if (!currentUser.CanManageOperations())
                return Result<RoomResponse>.Forbidden("Chỉ lễ tân và quản lý mới có quyền xem thông tin phòng.");

            if (id <= 0)
                return Result<RoomResponse>.BadRequest("id", "Mã phòng phải lớn hơn 0.");

            return await roomRepository.GetByIdAsync(id, ct) is { } room
                ? Result<RoomResponse>.Success(room)
                : Result<RoomResponse>.NotFound("Không tìm thấy phòng.");
        }

        // Kiểm tra quyền và dữ liệu trước khi yêu cầu tạo phòng.
        public async Task<Result<RoomResponse>> CreateRoom(CreateRoomRequest request, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            if (!currentUser.IsManager())
                return Result<RoomResponse>.Forbidden("Chỉ quản lý mới có quyền tạo phòng.");

            var errors = new Dictionary<string, string[]>();
            var roomName = ValidateText(request.RoomName, "roomName", "Tên phòng", RoomNameMaxLength, errors);
            var roomType = ValidateText(request.RoomType, "roomType", "Loại phòng", RoomTypeMaxLength, errors);
            if (errors.Count > 0)
                return Result<RoomResponse>.ValidationFailed(errors);

            return await roomRepository.CreateAsync(roomName!, roomType!, ct);
        }

        // Kiểm tra quyền, mã phòng và trạng thái trước khi cập nhật.
        public async Task<Result<RoomResponse>> UpdateRoom(long id, UpdateRoomRequest request, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // Chỉ quản lý được thay đổi phòng (OPS-01).
            if (!currentUser.IsManager())
                return Result<RoomResponse>.Forbidden("Chỉ quản lý mới có quyền cập nhật thông tin phòng.");

            // Kiểm tra mã phòng và trạng thái yêu cầu.
            if (id <= 0)
                return Result<RoomResponse>.BadRequest("id", "Mã phòng phải lớn hơn 0.");

            if (!request.HasChanges)
                return Result<RoomResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa.");

            // Trường không gửi (null) giữ nguyên; trường gửi lên phải hợp lệ như khi tạo.
            var errors = new Dictionary<string, string[]>();
            var roomName = request.RoomName is null ? null
                : ValidateText(request.RoomName, "roomName", "Tên phòng", RoomNameMaxLength, errors);
            var roomType = request.RoomType is null ? null
                : ValidateText(request.RoomType, "roomType", "Loại phòng", RoomTypeMaxLength, errors);
            if (request.Status is { } status && !Enum.IsDefined(status))
                errors["status"] = ["Trạng thái phòng không hợp lệ."];
            if (errors.Count > 0)
                return Result<RoomResponse>.ValidationFailed(errors);

            return await roomRepository.UpdateAsync(id, request with { RoomName = roomName, RoomType = roomType }, ct);
        }

        // Bỏ khoảng trắng đầu cuối; báo lỗi nếu thiếu, rỗng hoặc vượt độ dài cột.
        internal static string? ValidateText(string? value, string field, string label, int maxLength,
            Dictionary<string, string[]> errors)
        {
            var trimmed = value?.Trim();
            if (string.IsNullOrEmpty(trimmed))
                errors[field] = [$"{label} không được để trống."];
            else if (trimmed.Length > maxLength)
                errors[field] = [$"{label} tối đa {maxLength} ký tự."];
            return trimmed;
        }


        // OPS-04: Tra phòng trống tại thời điểm hiện tại hoặc theo khoảng thời gian.
        public Task<Result<List<RoomResponse>>> GetAvailableRoomsAsync(
            DateTime? startTime,
            DateTime? endTime,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => QueryRoomsByTimeAsync(startTime, endTime, available: true, currentUser, ct);

        // OPS-04: Tra phòng không khả dụng tại thời điểm hiện tại hoặc theo khoảng thời gian.
        public Task<Result<List<RoomResponse>>> GetUnavailableRoomsAsync(
            DateTime? startTime,
            DateTime? endTime,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
            => QueryRoomsByTimeAsync(startTime, endTime, available: false, currentUser, ct);

        // Tra phòng theo tình trạng sử dụng tại thời điểm hiện tại hoặc theo khoảng giờ.
        private async Task<Result<List<RoomResponse>>> QueryRoomsByTimeAsync(
            DateTime? startTime,
            DateTime? endTime,
            bool available,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // Kiểm tra quyền trước khi tra phòng.
            if (!currentUser.CanManageOperations())
                return Result<List<RoomResponse>>.Forbidden("Chỉ lễ tân và quản lý mới có quyền tra cứu phòng.");

            // Nếu không có khoảng giờ, tìm theo thời điểm hiện tại.
            if (startTime is null && endTime is null)
            {
                var nowUtc = DateTime.UtcNow;
                var currentRooms = available
                    ? await roomRepository.GetAvailableAtAsync(nowUtc, ct)
                    : await roomRepository.GetUnAvailableAtAsync(nowUtc, ct);
                return Result<List<RoomResponse>>.Success(currentRooms);
            }

            // Yêu cầu đủ hai đầu mốc rồi kiểm tra thứ tự sau khi chuẩn hóa UTC.
            if (startTime is null || endTime is null)
                return Result<List<RoomResponse>>.BadRequest("time", "Cần truyền đủ cả startTime và endTime, hoặc bỏ trống cả hai để tra cứu hiện tại.");

            var startUtc = NormalizeUtc(startTime.Value);
            var endUtc = NormalizeUtc(endTime.Value);
            if (startUtc >= endUtc)
                return Result<List<RoomResponse>>.BadRequest("time", "Thời gian bắt đầu phải nhỏ hơn thời gian kết thúc.");

            // Tra phòng trống hoặc bận theo khoảng giờ đã kiểm tra.
            var rangeRooms = available
                ? await roomRepository.GetAvailableAsync(startUtc, endUtc, ct)
                : await roomRepository.GetUnAvailableAsync(startUtc, endUtc, ct);

            return Result<List<RoomResponse>>.Success(rangeRooms);
        }

        // Đưa thời điểm về UTC để so sánh và lưu thống nhất.
        private static DateTime NormalizeUtc(DateTime value) => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
