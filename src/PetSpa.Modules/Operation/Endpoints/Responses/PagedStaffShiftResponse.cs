// Định nghĩa dữ liệu trả về cho một trang ca làm và khóa để tải trang tiếp theo.
namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record PagedStaffShiftResponse(
        IReadOnlyList<StaffShiftResponse> Items,
        string? NextCursor
    );
}
