// Định nghĩa tên các claim chuẩn dùng trong JWT.
namespace PetSpa.SharedKernel.Application.Authentication;

public static class AuthClaimTypes
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string AccountType = "account_type";
    public const string CustomerId = "customer_id";
    public const string StaffId = "staff_id";
    public const string AccountId = "account_id";
}
