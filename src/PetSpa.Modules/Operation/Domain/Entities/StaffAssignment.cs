// Định nghĩa phân công nhân viên.


namespace PetSpa.Modules.Operation.Domain.Entities
{
    internal class StaffAssignment
    {
        public long Id { get; set; }
        public long ServiceSessionId { get; set; }
        public ServiceSession ServiceSession { get; set; } = null!;
        public long StaffId { get; set; }
        public Staff Staff { get; set; } = null!;
        public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
        // Thời điểm thu hồi/hủy phân công khi đổi người hoặc rút nhân viên.
        public DateTime? RevokedAt { get; set; }
        // Tài khoản giao và tài khoản thu hồi phân công (ID logic sang Auth, không FK).
        public long? AssignedByAccountId { get; set; }
        public long? RevokedByAccountId { get; set; }
        // Mã phân công mới thay thế bản ghi này (chỉ có giá trị khi đổi người ở OPS-07A).
        public long? ReplacedByAssignmentId { get; set; }
    }
}
