// Khai báo việc phát hành và kiểm tra các loại mã mà tầng nghiệp vụ xác thực sử dụng.
using System.Security.Claims;

namespace PetSpa.Modules.Auth.Application.Abstractions;

internal interface IJwtTokenService
{
    // Tạo JWT có chữ ký từ các claim và trả kèm thời điểm hết hạn.
    (string AccessToken, DateTime ExpiresAtUtc) Generate(IEnumerable<Claim> claims);
}

internal interface IActivationTokens
{
    // Phát hành mã kích hoạt gắn với mã khách hàng và số điện thoại.
    string Issue(long id, string phone);
    // Kiểm tra mã còn hạn và khớp hồ sơ hiện tại.
    bool Matches(string token, long id, string phone);
}

internal interface IPasswordResetTokens
{
    // Phát hành mã đặt lại mật khẩu gắn với phiên bản token của tài khoản (D-20).
    string Issue(long accountId, string phone, long tokenVersion);
    // Kiểm tra mã còn hạn và khớp tài khoản hiện tại.
    bool Matches(string token, long accountId, string phone, long tokenVersion);
}
