// Quy tắc giữ nhóm phiên trong hàng chờ của quầy (OPS-21, D-25).
using PetSpa.Modules.Billing.Contracts;
using PetSpa.Modules.Booking.Contracts;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Application.Services;

internal enum QueueDecision
{
    // Hiện trên hàng chờ: đang thực hiện hoặc chờ lập hóa đơn.
    Show,
    // Chưa hiện nhưng vẫn mở: hóa đơn UNPAID bị hủy thì nhóm quay lại hàng chờ (BILL-01).
    Hide,
    // Rời hẳn hàng chờ: không còn việc gì cho quầy với nhóm này.
    Close
}

internal static class CurrentSessionQueue
{
    // Phân loại một nhóm theo trạng thái lịch, phiên còn mở và hóa đơn hiệu lực (nếu có).
    // Chỉ đóng khi kết quả không thể đổi nữa: lịch đã hủy, lịch đã chốt mà không có dịch vụ hoàn thành
    // (D-24, không lập hóa đơn) hoặc hóa đơn đã PAID (chưa có nghiệp vụ hủy hay hoàn tiền hóa đơn PAID, D-15).
    public static QueueDecision Classify(BookingSessionGroup group,
        IReadOnlyCollection<ServiceSessionStatus> sessionStatuses, BookingInvoiceState? invoice)
    {
        // 1. Lịch đang thực hiện (đã check-in): luôn hiện.
        if (group.Status == BookingStatus.CONFIRMED)
            return QueueDecision.Show;

        // 2. Lịch đã hủy: không còn việc gì nữa.
        if (group.Status == BookingStatus.CANCELLED)
            return QueueDecision.Close;

        // 3. Lịch đã chốt (COMPLETED).
        if (group.Status == BookingStatus.COMPLETED)
        {
            // Hóa đơn đã thu tiền, hoặc không có phiên nào hoàn tất (không lập hóa đơn): rời hàng chờ.
            var invoicePaid = invoice is not null && invoice.Paid;
            var hasCompletedSession = sessionStatuses.Any(status => status == ServiceSessionStatus.COMPLETED);
            if (invoicePaid || !hasCompletedSession)
                return QueueDecision.Close;

            // Chưa có hóa đơn: hiện để quầy lập hóa đơn. Hóa đơn đang chờ thu: ẩn.
            return invoice is null ? QueueDecision.Show : QueueDecision.Hide;
        }

        // 4. Trạng thái khác (PENDING): chưa hiện.
        return QueueDecision.Hide;
    }
}
