// Định nghĩa phiên dịch vụ.

using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Domain.Entities
{
    internal class ServiceSession
    {
        public long Id { get; set; } 
        // Tham chiếu bằng mã đến chi tiết lịch hẹn do module Booking quản lý.
        public long BookingDetailId { get; set; }
        public long RoomId { get; set; }
        public Room Room { get; set; } = null!;
        public ServiceSessionStatus Status { get; set; } = ServiceSessionStatus.WAITING;
        public DateTime? ExpectedStartAt { get; set; }
        public DateTime? ExpectedFinishAt { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }
        // Sự cố khiến dịch vụ không thể thực hiện (D-24): lý do, thời điểm dừng và tài khoản báo.
        public string? IncidentReason { get; set; }
        public DateTime? InterruptedAt { get; set; }
        public long? InterruptedByAccountId { get; set; }
        // Thời điểm nhóm phiên rời hẳn hàng chờ của quầy (D-25): lịch đã thu tiền hoặc không cần lập hóa đơn.
        public DateTime? QueueClosedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public ICollection<StaffAssignment> StaffAssignments { get; set; } = [];


    }
}
