// Định nghĩa dữ liệu phòng dịch vụ trả về cho bên gọi.
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record RoomResponse
    (
        long Id,
        string RoomName,
        string RoomType,
        RoomStatus Status
    );
}
