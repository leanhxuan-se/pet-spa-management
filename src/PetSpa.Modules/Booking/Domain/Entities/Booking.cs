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
        public long[]? HandedOffDetailIds { get; set; }
        public DateTime? CancelledAt { get; set; }
        // Tài khoản hủy lịch (ID logic sang Auth, không FK).
        public long? CancelledByAccountId { get; set; }
        public bool LegacyHandoffNeedsReview { get; set; }
        public string? Note { get; set; }
        public BookingStatus Status { get; set; } = BookingStatus.PENDING;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<BookingDetail> BookingDetails { get; set; } = [];

        // Kiểm tra dấu bàn giao và danh sách chi tiết bàn giao có nhất quán với lịch.
        public bool HasCompleteHandoff()
        {
            // Kiểm tra thời điểm bàn giao và dấu cần rà soát.
            if (LegacyHandoffNeedsReview || SessionsCreatedAt is null || HandedOffDetailIds is not { Length: > 0 } ids)
                return false;

            // Đối chiếu tập mã đã bàn giao với các chi tiết hiện có.
            var handedOff = ids.ToHashSet();
            var current = BookingDetails.Select(detail => detail.Id).ToHashSet();
            return handedOff.Count == ids.Length && handedOff.IsSubsetOf(current)
                && BookingDetails.All(detail => detail.Status == BookingDetailStatus.CANCELLED || handedOff.Contains(detail.Id));
        }

        // Cắt phần nhỏ hơn micro giây để khớp độ chính xác của PostgreSQL.
        public static DateTime AtDatabasePrecision(DateTime time) => time.AddTicks(-(time.Ticks % 10));

        // Lấy thời điểm UTC hiện tại với độ chính xác của cột thời gian.
        public static DateTime UtcNow() => AtDatabasePrecision(DateTime.UtcNow);
    }
}
