// Lưu tùy chọn dịch vụ, giá tại thời điểm đặt và tiến độ của từng dòng lịch hẹn.
using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.Modules.Booking.Domain.Entities
{
    public class BookingDetail
    {
        public long Id { get; set; }
        public long BookingId { get; set; }
        public Booking Booking { get; set; } = null!;
        public long ServiceOptionsId { get; set; }
        public decimal UnitPrice { get; set; }
        public BookingDetailStatus Status { get; set; } = BookingDetailStatus.ASSIGNED;
        // Thời điểm dòng được bàn giao sang vận hành; null khi chưa bàn giao.
        public DateTime? HandedOffAt { get; set; }

        // Dòng đã kết thúc: hoàn thành, đã hủy hoặc dừng vì sự cố.
        public bool IsFinished()
            => Status is BookingDetailStatus.COMPLETED or BookingDetailStatus.CANCELLED or BookingDetailStatus.INTERRUPTED;

        // Tiến độ phiên chỉ đi tới: dòng chờ được bắt đầu, hoàn tất hoặc dừng vì sự cố;
        // dòng đang làm được hoàn tất hoặc dừng. Dòng đã kết thúc không đổi nữa.
        public bool CanSyncTo(BookingDetailStatus next) => next switch
        {
            BookingDetailStatus.WORKING => Status == BookingDetailStatus.ASSIGNED,
            BookingDetailStatus.COMPLETED or BookingDetailStatus.INTERRUPTED
                => Status is BookingDetailStatus.ASSIGNED or BookingDetailStatus.WORKING,
            _ => false
        };
    }
}
