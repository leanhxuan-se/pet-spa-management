// Định nghĩa dữ liệu gửi lên khi cập nhật phiên dịch vụ.
namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateServiceSessionRequest(
        long RoomId,
        DateTime ExpectedStartAt,
        DateTime ExpectedFinishAt
    );
}
