// Định nghĩa một trang thông báo của nhân viên; UnreadCount tính trên mọi thông báo, NextCursor null khi hết dữ liệu.
namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record MyNotificationListResponse(
        int UnreadCount,
        IReadOnlyList<StaffNotificationResponse> Items,
        long? NextCursor
    );
}
