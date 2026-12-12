// Đăng ký các tuyến đăng ký, đăng nhập, đăng xuất, kích hoạt và quản trị tài khoản.
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Auth.Application.Services;
using PetSpa.Modules.Auth.Endpoints.Requests;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Application.Dtos;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Auth.Endpoints;

internal static class AuthEndpoints
{
    // Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho xác thực.
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // Lỗi kết nối PostgreSQL được bộ xử lý ngoại lệ toàn cục của API chuyển thành 503.
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        // Đăng ký các tuyến tự phục vụ và áp dụng giới hạn theo IP.
        group.MapPost("/register", RegisterAsync).WithName("Register").AllowAnonymous()
            .RequireRateLimiting("auth-register").Produces<CustomerAccountResponse>(201).Produces(400).Produces(409).Produces(429);
        group.MapPost("/login", LoginAsync).WithName("Login").AllowAnonymous()
            .RequireRateLimiting("auth-login").Produces<LoginResponse>().Produces(400).Produces(401).Produces(429);
        group.MapPost("/password-reset", ResetPasswordAsync).WithName("ResetCustomerPassword").AllowAnonymous()
            .RequireRateLimiting("auth-register").Produces(204).Produces(400).Produces(429);
        group.MapPost("/logout", LogoutAsync).WithName("Logout").RequireAuthorization(AuthorizationPolicies.AuthenticatedAccount).Produces(204).Produces(401);
        // Mọi tài khoản đăng nhập tự đổi mật khẩu của mình; thành công thì token hiện tại cũng hết hiệu lực.
        group.MapPost("/change-password", ChangePasswordAsync).WithName("ChangeOwnPassword")
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedAccount)
            .RequireRateLimiting("auth-password").Produces(204).Produces(400).Produces(401).Produces(429);

        // Đăng ký các tuyến cấp mã kích hoạt và quản trị tài khoản theo quyền.
        group.MapPost("/customers/{customerId:long}/activation", IssueActivationAsync).WithName("IssueCustomerActivation")
            .RequireAuthorization(AuthorizationPolicies.CustomerManagement).Produces<ActivationResponse>().Produces(404);
        group.MapPost("/customers/{customerId:long}/password-reset", IssuePasswordResetAsync).WithName("IssueCustomerPasswordReset")
            .RequireAuthorization(AuthorizationPolicies.CustomerManagement).Produces<PasswordResetResponse>().Produces(404);
        group.MapPost("/staff-accounts", CreateStaffAsync).WithName("CreateStaffAccount")
            .RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin).Produces<StaffAccountResponse>(201)
            .Produces(400).Produces(404).Produces(409);
        group.MapPatch("/staff-accounts/{staffId:long}", UpdateStaffAsync).WithName("UpdateStaffAccount")
            .RequireAuthorization(AuthorizationPolicies.ManagerOrAdmin).Produces(204).Produces(400).Produces(404).Produces(409);
        return app;
    }

    // Kiểm tra số điện thoại, mật khẩu và mã kích hoạt rồi yêu cầu đăng ký khách hàng.
    private static async Task<IResult> RegisterAsync(RegisterRequest request, AccountService accounts, CancellationToken ct)
    {
        if (request.Phone is null || request.Phone.Length > 30 || !AccountPhone.IsVietnameseMobile(request.Phone) ||
            !ValidNewPassword(request.Password) || request.ActivationToken is not { Length: > 0 and <= 1024 })
            return InvalidRegistration();

        var result = await accounts.RegisterAsync(AccountPhone.Normalize(request.Phone), request.Password!, request.ActivationToken, ct);
        return result.Status switch
        {
            AccountChangeStatus.Success => Results.Created((string?)null, new CustomerAccountResponse(result.ProfileId!.Value)),
            AccountChangeStatus.Conflict => ApiProblems.Conflict("Số điện thoại đã có tài khoản.", ProblemCodes.Duplicate),
            _ => InvalidRegistration()
        };
    }

    // Đọc thông tin đăng nhập, gọi dịch vụ xác thực và trả token hoặc mã 401.
    private static async Task<IResult> LoginAsync(LoginRequest request, HttpContext context, LoginService login, CancellationToken ct)
    {
        // Loại yêu cầu thiếu số điện thoại hoặc mật khẩu.
        if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length > 30 ||
            string.IsNullOrEmpty(request.Password) || request.Password.Length > 4096)
            return ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["credentials"] = ["Cần số điện thoại và mật khẩu hợp lệ."]
            });

        // Chuẩn hóa số, xác thực tài khoản và yêu cầu client không lưu phản hồi vào bộ nhớ đệm.
        var response = await login.LoginAsync(AccountPhone.Normalize(request.Phone), request.Password, ct);
        context.Response.Headers.CacheControl = "no-store";
        return response is null
            ? ApiProblems.Unauthorized("Số điện thoại hoặc mật khẩu không đúng.")
            : Results.Ok(response);
    }

    // Yêu cầu thu hồi phiên đăng nhập và trả mã HTTP tương ứng.
    private static async Task<IResult> LogoutAsync(ClaimsPrincipal user, LoginService login, CancellationToken ct) =>
        await login.LogoutAsync(user, ct) ? Results.NoContent() : ApiProblems.Unauthorized("Phiên đăng nhập không còn hiệu lực.");

    // Kiểm tra dữ liệu rồi yêu cầu tài khoản đang đăng nhập đổi mật khẩu của chính mình.
    private static async Task<IResult> ChangePasswordAsync(
        ChangePasswordRequest request, HttpContext context, ClaimsPrincipal user, AccountService accounts, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(request.CurrentPassword) || request.CurrentPassword.Length > 4096 ||
            !ValidNewPassword(request.NewPassword))
            return ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["newPassword"] = ["Cần mật khẩu hiện tại và mật khẩu mới từ 12 đến 128 ký tự."]
            });

        context.Response.Headers.CacheControl = "no-store";
        return await accounts.ChangeOwnPasswordAsync(user, request.CurrentPassword, request.NewPassword!, ct) switch
        {
            AccountChangeStatus.Success => Results.NoContent(),
            AccountChangeStatus.Forbidden => ApiProblems.Unauthorized("Phiên đăng nhập không còn hiệu lực."),
            _ => ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["currentPassword"] = ["Mật khẩu hiện tại không đúng hoặc mật khẩu mới trùng mật khẩu cũ."]
            })
        };
    }

    // Cấp mã kích hoạt theo mã khách hàng và trả mã 404 nếu hồ sơ không đủ điều kiện.
    private static async Task<IResult> IssueActivationAsync(long customerId, HttpContext context, AccountService accounts, CancellationToken ct)
    {
        // Yêu cầu mã kích hoạt từ hồ sơ khách hàng.
        var token = await accounts.IssueActivationAsync(customerId, ct);
        if (token is null)
            return ApiProblems.NotFound("Không tìm thấy hồ sơ khách hàng đủ điều kiện kích hoạt.");
        // Trả mã kích hoạt với chỉ thị không lưu bộ nhớ đệm.
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new ActivationResponse(token));
    }

    // Cấp mã đặt lại mật khẩu cho khách đã được xác minh tại quầy.
    private static async Task<IResult> IssuePasswordResetAsync(
        long customerId, HttpContext context, ClaimsPrincipal actor, AccountService accounts, CancellationToken ct)
    {
        var token = await accounts.IssuePasswordResetAsync(customerId, actor, ct);
        if (token is null)
            return ApiProblems.NotFound("Không tìm thấy tài khoản khách hàng đủ điều kiện đặt lại mật khẩu.");
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new PasswordResetResponse(token));
    }

    // Đặt mật khẩu mới bằng mã quầy cấp; mọi lý do từ chối trả cùng một lỗi để không lộ tài khoản có tồn tại hay không.
    private static async Task<IResult> ResetPasswordAsync(PasswordResetRequest request, AccountService accounts, CancellationToken ct)
    {
        if (!ValidNewPassword(request.Password))
            return ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["password"] = ["Mật khẩu mới phải có từ 12 đến 128 ký tự."]
            });

        var valid = request.Phone is { Length: <= 30 } && AccountPhone.IsVietnameseMobile(request.Phone) &&
            request.ResetToken is { Length: > 0 and <= 1024 } &&
            await accounts.ResetCustomerPasswordAsync(
                AccountPhone.Normalize(request.Phone), request.Password!, request.ResetToken, ct) == AccountChangeStatus.Success;
        return valid
            ? Results.NoContent()
            : ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["resetToken"] = ["Không thể đặt lại mật khẩu với thông tin đã cung cấp."]
            });
    }

    // Kiểm tra mã và mật khẩu rồi gửi yêu cầu tạo tài khoản nhân viên.
    private static async Task<IResult> CreateStaffAsync(
        StaffAccountRequest request, ClaimsPrincipal actor, AccountService accounts, CancellationToken ct)
    {
        if (request.StaffId <= 0 || !ValidNewPassword(request.Password))
            return InvalidStaffAccount();
        var result = await accounts.CreateStaffAsync(request.StaffId, request.Password!, actor, ct);
        return result.Status == AccountChangeStatus.Success
            ? Results.Created((string?)null, new StaffAccountResponse(request.StaffId))
            : StaffChangeResult(result.Status);
    }

    // Kiểm tra dữ liệu trước khi yêu cầu đổi mật khẩu hoặc bật, tắt tài khoản nhân viên.
    private static async Task<IResult> UpdateStaffAsync(long staffId, UpdateStaffAccountRequest request,
        ClaimsPrincipal actor, AccountService accounts, CancellationToken ct)
    {
        if (staffId <= 0 || (request.Password is null && !request.IsEnabled.HasValue) ||
            (request.Password is not null && !ValidNewPassword(request.Password)))
            return InvalidStaffAccount();

        return StaffChangeResult(await accounts.UpdateStaffAsync(staffId, request.Password, request.IsEnabled, actor, ct));
    }

    // Đổi kết quả thay đổi tài khoản nhân viên thành mã HTTP phù hợp.
    private static IResult StaffChangeResult(AccountChangeStatus status) => status switch
    {
        AccountChangeStatus.Success => Results.NoContent(),
        AccountChangeStatus.Missing => ApiProblems.NotFound("Không tìm thấy nhân viên hoặc tài khoản."),
        AccountChangeStatus.Forbidden => ApiProblems.Forbidden("Bạn không có quyền thay đổi tài khoản này."),
        AccountChangeStatus.Conflict => ApiProblems.Conflict("Tài khoản xung đột với trạng thái hiện tại."),
        _ => InvalidStaffAccount()
    };

    // Kiểm tra độ dài mật khẩu mới.
    private static bool ValidNewPassword(string? value) => value is { Length: >= 12 and <= 128 } && !string.IsNullOrWhiteSpace(value);

    // Trả cùng một lỗi đăng ký cho các trường hợp dữ liệu xác minh không hợp lệ.
    private static IResult InvalidRegistration() =>
        ApiProblems.Validation(new Dictionary<string, string[]>
        {
            ["registration"] = ["Không thể kích hoạt tài khoản với thông tin đã cung cấp."]
        });

    // Trả lỗi dữ liệu tài khoản nhân viên, kèm quy tắc độ dài mật khẩu.
    private static IResult InvalidStaffAccount() =>
        ApiProblems.Validation(new Dictionary<string, string[]>
        {
            ["password"] = ["Cần mã nhân viên hợp lệ và mật khẩu từ 12 đến 128 ký tự."]
        });

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record RegisterRequest(string? Phone, string? Password, string? ActivationToken);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record StaffAccountRequest(long StaffId, string? Password);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record UpdateStaffAccountRequest(string? Password, bool? IsEnabled);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record PasswordResetRequest(string? Phone, string? Password, string? ResetToken);

    private sealed record ActivationResponse(string ActivationToken);
    private sealed record PasswordResetResponse(string ResetToken);
    private sealed record CustomerAccountResponse(long CustomerId);
    private sealed record StaffAccountResponse(long StaffId);
}
