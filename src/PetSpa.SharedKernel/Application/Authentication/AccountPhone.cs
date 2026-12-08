// Định nghĩa quy tắc chuẩn hóa và kiểm tra số di động Việt Nam.
using System.Text.RegularExpressions;

namespace PetSpa.SharedKernel.Application.Authentication;

public static partial class AccountPhone
{
    // Chuẩn hóa số điện thoại và chuyển đầu số di động Việt Nam về dạng nội địa khi phù hợp.
    public static string Normalize(string phone)
    {
        var trimmed = phone.Trim();
        if (trimmed.Length == 12 && trimmed.StartsWith("+84", StringComparison.Ordinal))
        {
            var local = "0" + trimmed[3..];
            if (LocalMobilePattern().IsMatch(local))
                return local;
        }
        return trimmed;
    }

    // Kiểm tra số điện thoại có khớp định dạng di động Việt Nam.
    public static bool IsVietnameseMobile(string phone) => LocalMobilePattern().IsMatch(Normalize(phone));

    // Cung cấp biểu thức chính quy cho số di động Việt Nam dạng nội địa.
    [GeneratedRegex(@"\A0[35789][0-9]{8}\z", RegexOptions.CultureInvariant)]
    private static partial Regex LocalMobilePattern();
}
