// Đăng ký các chính sách xác thực và phân quyền dùng chung cho các tuyến API.
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Auth;

public static class AuthorizationRegistration
{
    // Đăng ký các chính sách phân quyền.
    public static IServiceCollection AddAuthPolicies(this IServiceCollection services)
    {
        return services.AddAuthorization(options =>
        {
            // Tạo chính sách yêu cầu tài khoản hợp lệ và dùng mặc định cho API.
            var authenticatedAccount = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(context => context.User.HasValidAccount())
                .Build();

            options.DefaultPolicy = authenticatedAccount;
            options.FallbackPolicy = authenticatedAccount;
            options.AddPolicy(AuthorizationPolicies.AuthenticatedAccount, authenticatedAccount);

            // Mỗi chính sách dùng đúng helper mà service dùng, để tầng route và tầng nghiệp vụ không lệch nhau.
            AddClaimsPolicy(options, AuthorizationPolicies.CustomerOnly, user => user.GetCustomerId() is not null);
            AddClaimsPolicy(options, AuthorizationPolicies.StaffOnly, user => user.HasStaffRole());
            AddClaimsPolicy(options, AuthorizationPolicies.FrontDesk, user => user.HasFrontDeskRole());
            AddClaimsPolicy(options, AuthorizationPolicies.CustomerManagement, user => user.HasFrontDeskRole());
            AddClaimsPolicy(options, AuthorizationPolicies.Manager, user => user.IsManager());
            AddClaimsPolicy(options, AuthorizationPolicies.ManagerOrAdmin, user => user.CanManageStaff());
        });
    }

    // Tạo chính sách yêu cầu tài khoản đã xác thực và thỏa điều kiện đọc từ claim.
    private static void AddClaimsPolicy(AuthorizationOptions options, string name, Func<System.Security.Claims.ClaimsPrincipal, bool> allowed)
        => options.AddPolicy(name, policy => policy.RequireAuthenticatedUser().RequireAssertion(context => allowed(context.User)));
}
