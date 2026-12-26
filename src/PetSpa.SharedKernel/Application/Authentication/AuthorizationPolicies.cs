// Định nghĩa tên chính sách phân quyền dùng chung, theo ma trận quyền ở mục 9 Quy tắc nghiệp vụ.
//
// | Chính sách           | Vai trò được phép                | Dùng cho                                              |
// |----------------------|----------------------------------|-------------------------------------------------------|
// | AuthenticatedAccount | mọi tài khoản hợp lệ             | tuyến tự kiểm tra ownership (hồ sơ, booking của mình) |
// | CustomerOnly         | customer                         | gợi ý dịch vụ bằng AI (D-27)                          |
// | StaffOnly            | mọi tài khoản nhân sự            | /api/me, vào/kết thúc ca, bắt đầu/hoàn tất phiên      |
// | FrontDesk            | receptionist, manager            | khách, booking, phiên, phân công, hóa đơn, giảm giá   |
// | CustomerManagement   | receptionist, manager            | như FrontDesk; thú cưng và specialNote (BR-CUS-08)    |
// | Manager              | manager                          | ghi danh mục, ghi phòng                               |
// | ManagerOrAdmin       | manager, admin                   | nhân viên, ca làm, tài khoản nhân viên                |
//
// Admin là vai trò quản trị hệ thống, không tham gia nghiệp vụ quầy (BR-AUTH-03). Xem docs/decisions.md D-06.
namespace PetSpa.SharedKernel.Application.Authentication;

public static class AuthorizationPolicies
{
    public const string AuthenticatedAccount = nameof(AuthenticatedAccount);
    public const string CustomerOnly = nameof(CustomerOnly);
    public const string StaffOnly = nameof(StaffOnly);
    public const string FrontDesk = nameof(FrontDesk);
    public const string CustomerManagement = nameof(CustomerManagement);
    public const string Manager = nameof(Manager);
    public const string ManagerOrAdmin = nameof(ManagerOrAdmin);
}
