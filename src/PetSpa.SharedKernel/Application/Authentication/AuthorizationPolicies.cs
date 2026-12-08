// Định nghĩa tên chính sách phân quyền dùng chung, theo ma trận quyền ở mục 9 Quy tắc nghiệp vụ.
//
// | Chính sách           | Vai trò được phép                | Dùng cho                                              |
// |----------------------|----------------------------------|-------------------------------------------------------|
// | AuthenticatedAccount | mọi tài khoản hợp lệ             | tuyến tự kiểm tra ownership (hồ sơ, booking của mình) |
// | StaffOnly            | mọi tài khoản nhân sự            | /api/me, vào/kết thúc ca, bắt đầu/hoàn tất phiên      |
// | FrontDesk            | receptionist, manager            | khách, booking, phiên, phân công, hóa đơn, tra phòng  |
// | CustomerManagement   | receptionist, manager            | như FrontDesk, đặt tên theo nghiệp vụ khách hàng      |
// | Receptionist         | receptionist                     | ghi specialNote (BR-CUS-08, BR-OPS-11)                |
// | Manager              | manager                          | ghi danh mục, ghi phòng, giảm giá                     |
// | ManagerOrAdmin       | manager, admin                   | nhân viên, ca làm, tài khoản nhân viên                |
//
// Admin là vai trò quản trị hệ thống, không tham gia nghiệp vụ quầy (BR-AUTH-03). Xem docs/decisions.md D-06.
namespace PetSpa.SharedKernel.Application.Authentication;

public static class AuthorizationPolicies
{
    public const string AuthenticatedAccount = nameof(AuthenticatedAccount);
    public const string StaffOnly = nameof(StaffOnly);
    public const string FrontDesk = nameof(FrontDesk);
    public const string CustomerManagement = nameof(CustomerManagement);
    public const string Receptionist = nameof(Receptionist);
    public const string Manager = nameof(Manager);
    public const string ManagerOrAdmin = nameof(ManagerOrAdmin);
}
