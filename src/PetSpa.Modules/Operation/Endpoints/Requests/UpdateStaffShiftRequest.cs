// Định nghĩa body của PATCH /api/staff-shifts/{id}: trường không gửi giữ nguyên giá trị.
// Gửi ngày/giờ để điều chỉnh lịch ca (quản lý, admin), hoặc gửi status để vào ca (WORKING) hay kết thúc ca (COMPLETED).
using System.Text.Json.Serialization;
using PetSpa.Modules.Operation.Domain.Enums;

namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateStaffShiftRequest(
        DateOnly? ShiftDate = null,
        TimeOnly? StartTime = null,
        TimeOnly? EndTime = null,
        StaffShiftStatus? Status = null
    )
    {
        // Có ít nhất một trường lịch ca.
        [JsonIgnore]
        public bool HasSchedule => ShiftDate is not null || StartTime is not null || EndTime is not null;
    }
}
