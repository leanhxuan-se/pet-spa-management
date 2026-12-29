// Khai báo các thao tác đọc và ghi tài khoản đăng nhập mà tầng nghiệp vụ sử dụng.
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Auth.Domain.Entities;

namespace PetSpa.Modules.Auth.Application.Abstractions;

internal interface IAccountRepository
{
    // Mở giao dịch ghi cho tài khoản.
    Task<IDbContextTransaction> BeginWriteAsync(CancellationToken ct);

    // Đọc tài khoản theo số đăng nhập, không theo dõi thay đổi.
    Task<Account?> GetByPhoneAsync(string phone, CancellationToken ct);
    // Đọc tài khoản theo mã, không theo dõi thay đổi.
    Task<Account?> GetByIdAsync(long id, CancellationToken ct);
    // Đọc tài khoản của khách hàng, không theo dõi thay đổi.
    Task<Account?> GetByCustomerAsync(long customerId, CancellationToken ct);
    // Khách hàng đã có tài khoản hay chưa.
    Task<bool> ExistsForCustomerAsync(long customerId, CancellationToken ct);

    // Tải tài khoản khách hàng theo số đăng nhập (có theo dõi thay đổi) để cập nhật.
    Task<Account?> GetTrackedCustomerByPhoneAsync(string phone, CancellationToken ct);
    // Tải tài khoản đang bật theo mã (có theo dõi thay đổi) để cập nhật.
    Task<Account?> GetTrackedEnabledAsync(long id, CancellationToken ct);
    // Tải tài khoản nhân viên (có theo dõi thay đổi) để cập nhật.
    Task<Account?> GetTrackedByStaffAsync(long staffId, CancellationToken ct);

    // Ghi lần đăng nhập nếu tài khoản chưa bị đổi kể từ lúc đọc `account`; trả false nếu đã bị đổi.
    // newPasswordHash khác null thì lưu luôn mật khẩu băm theo thuật toán mới.
    Task<bool> TryRecordLoginAsync(Account account, string? newPasswordHash, CancellationToken ct);
    // Tăng số lần sai; đủ `maxAttempts` thì khóa đến `lockedUntil` và đếm lại từ 0.
    Task RecordFailedLoginAsync(long id, int maxAttempts, DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct);
    // Tăng TokenVersion nếu nó vẫn bằng `version`; trả false nếu đã bị đổi.
    Task<bool> TryRevokeTokensAsync(long id, long version, CancellationToken ct);

    // Khóa hàng tài khoản của các nhân viên trong giao dịch của bên gọi (D-28), giữ đến khi giao dịch đó kết thúc.
    Task LockByStaffAsync(long[] staffIds, DbTransaction transaction, CancellationToken ct);
    // Trong các nhân viên cho trước, lấy mã của những người có tài khoản đang bật và không bị khóa tạm.
    Task<List<long>> GetStaffIdsAbleToLogInAsync(long[] staffIds, CancellationToken ct);

    // Thêm tài khoản mới; trả false nếu trùng số đăng nhập hoặc hồ sơ đã có tài khoản.
    Task<bool> TryInsertAsync(Account account, CancellationToken ct);
    // Lưu tài khoản đang theo dõi; trả false nếu TokenVersion vừa bị đổi ở yêu cầu khác.
    Task<bool> TrySaveAsync(CancellationToken ct);
}
