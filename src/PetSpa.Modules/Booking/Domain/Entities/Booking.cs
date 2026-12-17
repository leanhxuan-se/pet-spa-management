// Lưu lịch hẹn, thông tin liên hệ, mốc bàn giao và các chi tiết dịch vụ.

using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.Modules.Booking.Domain.Entities

{
    public class Booking
    {
        public long Id { get; set; }
        public long CustomerId { get; set; }
        public long PetId { get; set; }
        public DateTime? BookingTime { get; set; }
        public DateTime? CheckIn { get; set; }
        public DateTime? CheckOut { get; set; }
        public string? ContactName { get; set; }
        public string? ContactPhone { get; set; }
        public DateTime? SessionsCreatedAt { get; set; }
        public DateTime? CancelledAt { get; set; }
        // Tài khoản hủy lịch (ID logic sang Auth, không FK).
        public long? CancelledByAccountId { get; set; }
        public string? Note { get; set; }
        public BookingStatus Status { get; set; } = BookingStatus.PENDING;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<BookingDetail> BookingDetails { get; set; } = [];

        // Lấy mã các chi tiết đã bàn giao, tăng dần.
        public long[] HandedOffDetailIds()
            => BookingDetails.Where(detail => detail.HandedOffAt is not null).Select(detail => detail.Id).Order().ToArray();

        // Kiểm tra lịch đã bàn giao và mọi chi tiết chưa hủy đều nằm trong tập bàn giao.
        public bool HasCompleteHandoff()
            => SessionsCreatedAt is not null
                && BookingDetails.Any(detail => detail.HandedOffAt is not null)
                && BookingDetails.All(detail => detail.Status == BookingDetailStatus.CANCELLED || detail.HandedOffAt is not null);

        // Cắt phần nhỏ hơn micro giây để khớp độ chính xác của PostgreSQL.
        public static DateTime AtDatabasePrecision(DateTime time) => time.AddTicks(-(time.Ticks % 10));

        // Lấy thời điểm UTC hiện tại với độ chính xác của cột thời gian.
        public static DateTime UtcNow() => AtDatabasePrecision(DateTime.UtcNow);
    }
}
