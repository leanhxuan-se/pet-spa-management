// Xử lý quản lý phòng và tra tình trạng sử dụng theo thời gian.
using System.Security.Claims;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Domain;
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

            var room = await roomRepository.GetByIdAsync(id, ct);
            if (room is null)
                return Result<RoomResponse>.NotFound("Không tìm thấy phòng.");

            return Result<RoomResponse>.Success(room);
        }

        // Kiểm tra quyền và dữ liệu trước khi yêu cầu tạo phòng.
        public async Task<Result<RoomResponse>> CreateRoom(CreateRoomRequest request, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // 1. Chỉ quản lý được tạo phòng (OPS-01).
            if (!currentUser.IsManager())
                return Result<RoomResponse>.Forbidden("Chỉ quản lý mới có quyền tạo phòng.");

            // 2. Kiểm tra tên và loại phòng (bỏ khoảng trắng hai đầu, không rỗng, không quá dài).
            var errors = new Dictionary<string, string[]>();
            var roomName = ValidateText(request.RoomName, "roomName", "Tên phòng", RoomNameMaxLength, errors);
            var roomType = ValidateText(request.RoomType, "roomType", "Loại phòng", RoomTypeMaxLength, errors);
            if (errors.Count > 0)
                return Result<RoomResponse>.ValidationFailed(errors);

            // 3. Lưu phòng; repository trả lỗi trùng (Duplicate) nếu tên phòng đã tồn tại.
            return await roomRepository.CreateAsync(roomName!, roomType!, ct);
        }

        // Kiểm tra quyền, mã phòng và trạng thái trước khi cập nhật.
        public async Task<Result<RoomResponse>> UpdateRoom(long id, UpdateRoomRequest request, ClaimsPrincipal currentUser, CancellationToken ct)
        {
            // 1. Chỉ quản lý được thay đổi phòng (OPS-01).
            if (!currentUser.IsManager())
                return Result<RoomResponse>.Forbidden("Chỉ quản lý mới có quyền cập nhật thông tin phòng.");

            // 2. Kiểm tra mã phòng và body có trường cần sửa.
            if (id <= 0)
                return Result<RoomResponse>.BadRequest("id", "Mã phòng phải lớn hơn 0.");

            if (!request.HasChanges)
                return Result<RoomResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa.");

            // 3. Trường không gửi (null) giữ nguyên; trường gửi lên phải hợp lệ như khi tạo.
            var errors = new Dictionary<string, string[]>();
            string? roomName = null;
            if (request.RoomName is not null)
                roomName = ValidateText(request.RoomName, "roomName", "Tên phòng", RoomNameMaxLength, errors);

            string? roomType = null;
            if (request.RoomType is not null)
                roomType = ValidateText(request.RoomType, "roomType", "Loại phòng", RoomTypeMaxLength, errors);

            if (request.Status.HasValue && !Enum.IsDefined(request.Status.Value))
                errors["status"] = ["Trạng thái phòng không hợp lệ."];
            if (errors.Count > 0)
                return Result<RoomResponse>.ValidationFailed(errors);

            // 4. Gửi bản đã bỏ khoảng trắng của tên và loại phòng xuống repository để lưu.
            var cleaned = request with { RoomName = roomName, RoomType = roomType };
            return await roomRepository.UpdateAsync(id, cleaned, ct);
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
            // 1. Kiểm tra quyền trước khi tra phòng.
            if (!currentUser.CanManageOperations())
                return Result<List<RoomResponse>>.Forbidden("Chỉ lễ tân và quản lý mới có quyền tra cứu phòng.");

            // 2. Không gửi khoảng giờ: tra theo thời điểm hiện tại.
            if (startTime is null && endTime is null)
            {
                var nowUtc = DateTime.UtcNow;
                List<RoomResponse> currentRooms;
                if (available)
                    currentRooms = await roomRepository.GetAvailableAtAsync(nowUtc, ct);
                else
                    currentRooms = await roomRepository.GetUnAvailableAtAsync(nowUtc, ct);
                return Result<List<RoomResponse>>.Success(currentRooms);
            }

            // 3. Có gửi thì phải đủ hai mốc, và mốc đầu nhỏ hơn mốc cuối sau khi đổi về UTC.
            if (startTime is null || endTime is null)
                return Result<List<RoomResponse>>.BadRequest("time", "Cần truyền đủ cả startTime và endTime, hoặc bỏ trống cả hai để tra cứu hiện tại.");

            var startUtc = UtcTime.Normalize(startTime.Value);
            var endUtc = UtcTime.Normalize(endTime.Value);
            if (startUtc >= endUtc)
                return Result<List<RoomResponse>>.BadRequest("time", "Thời gian bắt đầu phải nhỏ hơn thời gian kết thúc.");

            // 4. Tra phòng trống hoặc bận trong khoảng giờ.
            List<RoomResponse> rangeRooms;
            if (available)
                rangeRooms = await roomRepository.GetAvailableAsync(startUtc, endUtc, ct);
            else
                rangeRooms = await roomRepository.GetUnAvailableAsync(startUtc, endUtc, ct);

            return Result<List<RoomResponse>>.Success(rangeRooms);
        }
    }
}
