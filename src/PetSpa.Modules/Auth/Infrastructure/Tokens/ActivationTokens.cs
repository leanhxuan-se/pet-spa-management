// Định nghĩa phát hành và kiểm tra mã kích hoạt cho khách hàng.
using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using PetSpa.Modules.Auth.Application.Abstractions;

namespace PetSpa.Modules.Auth.Infrastructure.Tokens;

internal sealed class ActivationTokens(IDataProtectionProvider provider) : IActivationTokens
{
    private readonly ITimeLimitedDataProtector protector = provider
        .CreateProtector("PetSpa.Auth.CustomerRegistration.v1").ToTimeLimitedDataProtector();

    // Tạo mã kích hoạt có thời hạn từ thông tin hồ sơ khách hàng.
    public string Issue(long id, string phone) => protector.Protect(Payload(id, phone), TimeSpan.FromMinutes(15));

    // Giải mã và đối chiếu mã kích hoạt với hồ sơ khách hàng hiện tại.
    public bool Matches(string token, long id, string phone)
    {
        try
        {
            return protector.Unprotect(token) == Payload(id, phone);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return false;
        }
    }

    // Ghép mã khách hàng và số điện thoại thành dữ liệu được bảo vệ.
    private static string Payload(long id, string phone) => FormattableString.Invariant($"{id}:{phone}");
}
