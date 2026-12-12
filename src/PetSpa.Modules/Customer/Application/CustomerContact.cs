// Định nghĩa thông tin liên hệ khách hàng.
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Customer.Application;

internal static class CustomerContact
{
    public const int FullNameMaxLength = 150;
    public const int EmailMaxLength = 255;
    public const int PhoneMaxLength = 30;

    // Chuẩn hóa số điện thoại khách hàng theo cùng quy tắc với tài khoản.
    public static string NormalizePhone(string phone) => AccountPhone.Normalize(phone);

    // Loại khoảng trắng ngoài và chuyển email về chữ thường, trả null khi bỏ trống.
    public static string? NormalizeEmail(string? email)
        => string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    // Đổi từ khóa chỉ gồm chữ số và dấu ngăn cách thành dãy số để tìm, +84 thành 0; trả null nếu không phải số điện thoại.
    public static string? PhoneSearchDigits(string keyword)
    {
        var compact = string.Concat(keyword.Where(character => character is not (' ' or '.' or '-')));
        if (compact.StartsWith("+84", StringComparison.Ordinal))
            compact = "0" + compact[3..];
        return compact.Length > 0 && compact.All(char.IsAsciiDigit) ? compact : null;
    }

    // Kiểm tra số di động Việt Nam sau khi chuẩn hóa.
    public static bool IsValidPhone(string? phone)
        => phone is not null && AccountPhone.IsVietnameseMobile(phone);
}
