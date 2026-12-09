// Định nghĩa dữ liệu gửi lên khi tạo phòng dịch vụ; tầng nghiệp vụ kiểm tra bắt buộc và độ dài.
namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record CreateRoomRequest(
        string? RoomName,
        string? RoomType
        );
}
