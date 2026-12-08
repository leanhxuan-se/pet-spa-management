using Microsoft.Extensions.DependencyInjection;
// Đăng ký các chính sách xác thực và phân quyền dùng chung cho các tuyến API.
using Microsoft.AspNetCore.Authorization;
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

            // Áp dụng chính sách nhân viên và lễ tân cho các tuyến tương ứng.
            options.AddPolicy(AuthorizationPolicies.StaffOnly, policy =>
                policy.RequireAuthenticatedUser()
                    .RequireAssertion(context => context.User.HasStaffRole()));

            var frontDesk = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(context => context.User.HasFrontDeskRole())
                .Build();
            options.AddPolicy(AuthorizationPolicies.CustomerManagement, frontDesk);
            options.AddPolicy(AuthorizationPolicies.FrontDesk, frontDesk);

            // Khai báo quyền quản lý danh mục và quyền quản lý hoặc quản trị viên.
            options.AddPolicy(AuthorizationPolicies.ResourceManager, policy =>
                policy.RequireAuthenticatedUser()
                    .RequireAssertion(context => context.User.HasStaffRole())
                    .RequireRole(AccountRoles.Manager));

            options.AddPolicy(AuthorizationPolicies.ManagerOrAdmin, policy =>
                policy.RequireAuthenticatedUser()
                    .RequireAssertion(context => context.User.HasStaffRole())
                    .RequireRole(AccountRoles.Manager, AccountRoles.Admin));
        });
    }
}
