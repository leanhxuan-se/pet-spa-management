// Định nghĩa body của PATCH /api/me/notifications/{id}; hiện chỉ hỗ trợ đánh dấu đã đọc.
namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateNotificationRequest(bool? IsRead = null);
}
