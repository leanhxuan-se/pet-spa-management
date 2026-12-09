// Định nghĩa dữ liệu gửi lên khi tạo ca làm của nhân viên.
namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record CreateStaffShiftRequest(
        long StaffId,
        DateOnly ShiftDate,
        TimeOnly StartTime,
        TimeOnly EndTime
    );
}
