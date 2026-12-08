// Định nghĩa các vai trò được sử dụng để phân quyền tài khoản.
namespace PetSpa.SharedKernel.Application.Authentication;

public static class AccountRoles
{
    public const string Customer = "customer";
    public const string Staff = "staff";
    public const string Receptionist = "receptionist";
    public const string Manager = "manager";
    public const string Admin = "admin";
}
