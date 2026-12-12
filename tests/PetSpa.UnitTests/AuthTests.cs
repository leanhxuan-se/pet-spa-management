using Microsoft.AspNetCore.DataProtection;
using PetSpa.Modules.Auth.Infrastructure.Tokens;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.UnitTests;

// Số điện thoại đăng nhập và mã kích hoạt tài khoản khách.
public sealed class AuthTests
{
    [Fact]
    public void Normalize_converts_international_mobile_to_domestic_form()
        => Assert.Equal("0901234567", AccountPhone.Normalize("  +84901234567  "));

    [Theory]
    [InlineData("0901234567", true)]
    [InlineData("+84281234567", false)] // số bàn
    [InlineData("090123456", false)]    // thiếu chữ số
    public void IsVietnameseMobile_accepts_only_complete_mobile_numbers(string phone, bool expected)
        => Assert.Equal(expected, AccountPhone.IsVietnameseMobile(phone));

    [Fact]
    public void Activation_token_is_bound_to_customer_id_and_phone()
    {
        var activation = new ActivationTokens(new EphemeralDataProtectionProvider());
        var token = activation.Issue(21, "0901234567");

        Assert.True(activation.Matches(token, 21, "0901234567"));
        Assert.False(activation.Matches(token, 22, "0901234567"));
        Assert.False(activation.Matches(token, 21, "0901234568"));
        Assert.False(activation.Matches("invalid-token", 21, "0901234567"));
    }

    [Fact]
    public void Password_reset_token_is_bound_to_account_phone_and_token_version()
    {
        var provider = new EphemeralDataProtectionProvider();
        var resets = new PasswordResetTokens(provider);
        var token = resets.Issue(21, "0901234567", 3);

        Assert.True(resets.Matches(token, 21, "0901234567", 3));
        Assert.False(resets.Matches(token, 22, "0901234567", 3));
        Assert.False(resets.Matches(token, 21, "0901234568", 3));
        Assert.False(resets.Matches(token, 21, "0901234567", 4));
        // Mã kích hoạt và mã đặt lại mật khẩu không dùng thay nhau được.
        Assert.False(resets.Matches(new ActivationTokens(provider).Issue(21, "0901234567"), 21, "0901234567", 3));
    }
}
