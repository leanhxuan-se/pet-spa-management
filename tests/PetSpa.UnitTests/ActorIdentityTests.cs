using System.Security.Claims;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.UnitTests;

// Mã tài khoản dùng để ghi người thực hiện (D-11).
public sealed class ActorIdentityTests
{
    private static ClaimsPrincipal Receptionist(params string[] accountIds) => new(new ClaimsIdentity(
        new[]
        {
            new Claim(AuthClaimTypes.Subject, "staff:3"),
            new Claim(AuthClaimTypes.Role, AccountRoles.Receptionist),
            new Claim(AuthClaimTypes.AccountType, AccountTypes.Staff),
            new Claim(AuthClaimTypes.StaffId, "3")
        }.Concat(accountIds.Select(id => new Claim(AuthClaimTypes.AccountId, id))),
        "test", AuthClaimTypes.Subject, AuthClaimTypes.Role));

    private static ClaimsPrincipal StaffAccount(string role, long staffId) => new(new ClaimsIdentity(
        [
            new Claim(AuthClaimTypes.Subject, $"staff:{staffId}"),
            new Claim(AuthClaimTypes.Role, role),
            new Claim(AuthClaimTypes.AccountType, AccountTypes.Staff),
            new Claim(AuthClaimTypes.StaffId, staffId.ToString())
        ], "test", AuthClaimTypes.Subject, AuthClaimTypes.Role));

    // BR-OPS-10 (D-22): chỉ chính nhân viên của ca ghi giờ vào/ra; quản lý và admin không ghi hộ.
    [Theory]
    [InlineData(AccountRoles.Staff, 4, 4, true)]
    [InlineData(AccountRoles.Staff, 4, 5, false)]
    [InlineData(AccountRoles.Manager, 2, 4, false)]
    [InlineData(AccountRoles.Admin, 1, 4, false)]
    [InlineData(AccountRoles.Receptionist, 3, 4, false)]
    [InlineData(AccountRoles.Staff, 4, 0, false)]
    public void Only_the_shift_owner_can_record_the_shift(string role, long actorStaffId, long shiftStaffId, bool expected)
        => Assert.Equal(expected, StaffAccount(role, actorStaffId).CanRecordStaffShift(shiftStaffId));

    // Quầy gồm lễ tân và quản lý; admin và nhân viên không thuộc quầy (D-06).
    [Theory]
    [InlineData(AccountRoles.Receptionist, true)]
    [InlineData(AccountRoles.Manager, true)]
    [InlineData(AccountRoles.Admin, false)]
    [InlineData(AccountRoles.Staff, false)]
    public void Front_desk_is_receptionist_and_manager(string role, bool expected)
        => Assert.Equal(expected, StaffAccount(role, 9).CanManageOperations());

    [Fact]
    public void Account_id_is_read_from_the_token_claim()
        => Assert.Equal(7, Receptionist("7").GetAccountId());

    [Theory]
    [InlineData()]
    [InlineData("0")]
    [InlineData("-7")]
    [InlineData("abc")]
    [InlineData("7", "8")]
    public void Account_id_is_null_when_the_claim_is_missing_or_invalid(params string[] accountIds)
        => Assert.Null(Receptionist(accountIds).GetAccountId());

    [Fact]
    public void Account_id_is_null_without_an_authenticated_account()
        => Assert.Null(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(AuthClaimTypes.AccountId, "7")])).GetAccountId());
}
