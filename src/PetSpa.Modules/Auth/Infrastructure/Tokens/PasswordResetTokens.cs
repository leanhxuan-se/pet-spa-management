// Định nghĩa phát hành và kiểm tra mã đặt lại mật khẩu cho khách hàng (D-20).
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using PetSpa.Modules.Auth.Application.Abstractions;

namespace PetSpa.Modules.Auth.Infrastructure.Tokens;

internal sealed class PasswordResetTokens(IDataProtectionProvider provider) : IPasswordResetTokens
{
    private readonly ITimeLimitedDataProtector protector = provider
        .CreateProtector("PetSpa.Auth.CustomerPasswordReset.v1").ToTimeLimitedDataProtector();

    // Mã gắn với phiên bản token của tài khoản. Đặt lại mật khẩu tăng phiên bản nên mỗi mã chỉ dùng được một lần.
    public string Issue(long accountId, string phone, long tokenVersion)
        => protector.Protect(Payload(accountId, phone, tokenVersion), TimeSpan.FromMinutes(15));

    public bool Matches(string token, long accountId, string phone, long tokenVersion)
    {
        try
        {
            return protector.Unprotect(token) == Payload(accountId, phone, tokenVersion);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return false;
        }
    }

    private static string Payload(long accountId, string phone, long tokenVersion)
        => FormattableString.Invariant($"{accountId}:{phone}:{tokenVersion}");
}
