// Định nghĩa dữ liệu gửi lên khi cập nhật ca làm của nhân viên.
namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateStaffShiftRequest(
        DateOnly ShiftDate,
        TimeOnly StartTime,
        TimeOnly EndTime
    );
}
