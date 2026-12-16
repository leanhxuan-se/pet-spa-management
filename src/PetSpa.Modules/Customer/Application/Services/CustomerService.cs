// Xử lý tra cứu và cập nhật hồ sơ khách hàng.
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PetSpa.Modules.Customer.Application.Abstractions;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.Modules.Customer.Infrastructure.Persistence;
using PetSpa.Modules.Customer.Infrastructure.Persistence.Configurations;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using CustomerTable = PetSpa.Modules.Customer.Domain.Entities.Customer;
using PetSpa.SharedKernel.Domain;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Customer.Application.Services;

internal sealed class CustomerService(
    CustomerDbContext db, IAccountLoginPhones loginPhones) : ICustomerService
{
    // Đọc khách hàng ACTIVE; keyword khớp một phần họ tên (không phân biệt hoa thường) hoặc một phần số điện thoại.
    public async Task<Result<CursorPage<CustomerResponse>>> GetAsync(string? keyword, PageWindow window, CancellationToken ct)
    {
        // 1. Bắt đầu từ truy vấn "mọi khách ACTIVE". IQueryable chỉ là câu truy vấn, chưa chạy xuống DB.
        var query = db.Customers.AsNoTracking().Where(x => x.Status == CustomerStatus.ACTIVE);

        // 2. Có từ khóa thì thêm điều kiện tìm kiếm.
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var name = keyword.Trim().Normalize();
            if (name.Length > CustomerContact.FullNameMaxLength || name.Contains('\0'))
                return Result<CursorPage<CustomerResponse>>.BadRequest("keyword",
                    $"Từ khóa phải là văn bản hợp lệ tối đa {CustomerContact.FullNameMaxLength} ký tự.");

            // Mẫu ILIKE "%từ khóa%" = chứa từ khóa, không phân biệt hoa thường.
            var namePattern = "%" + EscapeLikePattern(name) + "%";

            // Từ khóa trông như số điện thoại thì tìm cả theo số, ngược lại chỉ tìm theo tên.
            var digits = CustomerContact.PhoneSearchDigits(name);
            if (digits is not null)
                query = query.Where(x => x.Phone.Contains(digits) || EF.Functions.ILike(x.FullName, namePattern, "\\"));
            else
                query = query.Where(x => EF.Functions.ILike(x.FullName, namePattern, "\\"));
        }

        // 3. Sắp theo mã, lấy đúng một trang rồi mới chạy truy vấn (ToListAsync).
        var customers = await query
            .OrderBy(x => x.Id)
            .Skip(window.Skip).Take(window.Take)
            .ProjectToType<CustomerResponse>()
            .ToListAsync(ct);

        // 4. Trang rỗng vẫn là kết quả hợp lệ (200 với items rỗng).
        return Result<CursorPage<CustomerResponse>>.Success(CursorPaging.ToPage(customers, window));
    }

    // Trong mẫu LIKE, '%' và '_' là ký tự đại diện. Thêm '\' trước chúng (và trước chính '\')
    // để khách gõ "50%" thì tìm đúng chuỗi "50%" chứ không phải "50 + bất kỳ".
    private static string EscapeLikePattern(string value)
        => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    // Đọc khách hàng theo mã và trả kết quả tìm thấy.
    public async Task<Result<CustomerResponse>> GetByIdAsync(long id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking()
            .Where(x => x.Id == id)
            .ProjectToType<CustomerResponse>()
            .FirstOrDefaultAsync(ct);

        if (customer is null)
            return Result<CustomerResponse>.NotFound("Customer not found");
        return Result<CustomerResponse>.Success(customer);
    }

    // Lưu hồ sơ khách hàng mới. Dữ liệu đã được kiểm tra ở endpoint bằng validator của request.
    public async Task<Result<CustomerResponse>> CreateAsync(CreateCustomerRequest req, CancellationToken ct)
    {
        // 1. Chuẩn hóa thông tin liên hệ (bỏ khoảng trắng, đổi +84 về 0, email chữ thường) và tạo hồ sơ.
        var customer = new CustomerTable
        {
            FullName = req.FullName.Trim(),
            Phone = CustomerContact.NormalizePhone(req.Phone),
            Email = CustomerContact.NormalizeEmail(req.Email),
            Gender = req.Gender,
            DateOfBirth = req.DateOfBirth,
            Status = CustomerStatus.ACTIVE
        };
        db.Customers.Add(customer);

        // 2. Lưu; trùng số điện thoại hoặc email thì trả lỗi trùng.
        return await SaveAsync(customer, ct);
    }

    // Cập nhật các trường được gửi và làm mới dấu quyền nếu trạng thái đổi.
    public async Task<Result<CustomerResponse>> UpdateAsync(long id, UpdateCustomerRequest req, CancellationToken ct)
    {
        // 1. Mở giao dịch: hồ sơ (Customer) và số đăng nhập (Auth) phải đổi cùng nhau.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // 2. Đọc hồ sơ khách hàng cùng danh sách thú cưng.
        var customer = await db.Customers.Include(x => x.Pets).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (customer is null)
            return Result<CustomerResponse>.NotFound("Customer not found");

        // 3. Áp dụng các trường được gửi; trường không gửi (null) giữ nguyên.
        customer.Gender = req.Gender ?? customer.Gender;
        customer.DateOfBirth = req.DateOfBirth ?? customer.DateOfBirth;
        customer.FullName = req.FullName?.Trim() ?? customer.FullName;
        if (req.Phone is not null)
            customer.Phone = CustomerContact.NormalizePhone(req.Phone);
        customer.AvatarUrl = req.AvatarUrl?.Trim() ?? customer.AvatarUrl;
        if (!string.IsNullOrWhiteSpace(req.Note))
            customer.Note = req.Note;
        if (req.HasEmail)
            customer.Email = CustomerContact.NormalizeEmail(req.Email);

        // 4. Trạng thái đổi thì đổi luôn dấu quyền (AccessStamp), để JWT cũ của khách hết hiệu lực.
        if (req.Status.HasValue && req.Status.Value != customer.Status)
        {
            customer.Status = req.Status.Value;
            customer.AccessStamp = Guid.NewGuid();
        }

        // 5. Ghi thời điểm sửa rồi lưu hồ sơ.
        customer.UpdatedAt = DateTime.UtcNow;
        var saved = await SaveAsync(customer, ct);
        if (saved.Status != ResultStatus.Success)
            return saved;

        // 6. D-17: khách đăng nhập bằng số điện thoại hồ sơ nên số đăng nhập phải đổi theo.
        if (req.Phone is not null)
        {
            var changed = await loginPhones.TryChangeForCustomerAsync(id, customer.Phone, transaction.GetDbTransaction(), ct);
            if (!changed)
                return Result<CustomerResponse>.Duplicate("phone", "Số điện thoại đang là số đăng nhập của tài khoản khác.");
        }

        // 7. Xác nhận giao dịch.
        await transaction.CommitAsync(ct);
        return saved;
    }

    // Lưu hồ sơ, ánh xạ phản hồi và xử lý lỗi trùng thông tin liên hệ.
    private async Task<Result<CustomerResponse>> SaveAsync(CustomerTable customer, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsDuplicateContact(ex, out var constraintName))
        {
            // Gỡ hồ sơ lỗi khỏi DbContext để lần lưu sau không gửi lại nó.
            db.Entry(customer).State = EntityState.Detached;
            if (constraintName == CustomerConfiguration.UniquePhoneIndex)
                return Result<CustomerResponse>.Duplicate("phone", "Số điện thoại đã được đăng ký.");
            return Result<CustomerResponse>.Duplicate("email", "Email đã được đăng ký.");
        }

        return Result<CustomerResponse>.Success(customer.Adapt<CustomerResponse>());
    }

    // Lỗi lưu có phải do trùng số điện thoại hoặc email (vi phạm chỉ mục unique) hay không.
    private static bool IsDuplicateContact(DbUpdateException ex, out string? constraintName)
    {
        constraintName = null;
        if (ex.InnerException is not PostgresException postgres || postgres.SqlState != PostgresErrorCodes.UniqueViolation)
            return false;

        constraintName = postgres.ConstraintName;
        return constraintName == CustomerConfiguration.UniquePhoneIndex
            || constraintName == CustomerConfiguration.UniqueEmailIndex;
    }
}
