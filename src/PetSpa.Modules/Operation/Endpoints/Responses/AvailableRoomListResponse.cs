// Định nghĩa dữ liệu trả về cho danh sách phòng trả về khi tra khả dụng.

namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record AvailableRoomListResponse
    (
        IReadOnlyList<RoomResponse> AvailableRooms,
        IReadOnlyList<RoomResponse> UnavailableRoomNames
    );
}
