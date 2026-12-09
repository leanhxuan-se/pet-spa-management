// Định nghĩa dữ liệu trả về cho danh sách thông báo của nhân viên và số thông báo chưa đọc.
namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record MyNotificationListResponse(
        int UnreadCount,
        IReadOnlyList<StaffNotificationResponse> Items
    );
}
