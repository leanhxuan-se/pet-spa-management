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
        var query = db.Customers.AsNoTracking().Where(x => x.Status == CustomerStatus.ACTIVE);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var name = keyword.Trim().Normalize();
            if (name.Length > CustomerContact.FullNameMaxLength || name.Contains('\0'))
                return Result<CursorPage<CustomerResponse>>.BadRequest("keyword",
                    $"Từ khóa phải là văn bản hợp lệ tối đa {CustomerContact.FullNameMaxLength} ký tự.");

            var namePattern = $"%{name.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            query = CustomerContact.PhoneSearchDigits(name) is { } digits
                ? query.Where(x => x.Phone.Contains(digits) || EF.Functions.ILike(x.FullName, namePattern, "\\"))
                : query.Where(x => EF.Functions.ILike(x.FullName, namePattern, "\\"));
        }

        var customers = await query
            .OrderBy(x => x.Id)
            .Skip(window.Skip).Take(window.Take)
            .ProjectToType<CustomerResponse>()
            .ToListAsync(ct);

        // Trang rỗng vẫn là kết quả hợp lệ (200 với items rỗng).
        return Result<CursorPage<CustomerResponse>>.Success(CursorPaging.ToPage(customers, window));
    }

    // Đọc khách hàng theo mã và trả kết quả tìm thấy.
    public async Task<Result<CustomerResponse>> GetByIdAsync(long id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking()
            .Where(x => x.Id == id)
            .ProjectToType<CustomerResponse>()
            .FirstOrDefaultAsync(ct);

        return customer is null
            ? Result<CustomerResponse>.NotFound("Customer not found")
            : Result<CustomerResponse>.Success(customer);
    }

    // Kiểm tra dữ liệu và lưu hồ sơ khách hàng mới.
    public async Task<Result<CustomerResponse>> CreateAsync(CreateCustomerRequest req, CancellationToken ct)
    {
        // Chuẩn hóa thông tin liên hệ và tạo hồ sơ trước khi lưu.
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

        return await SaveAsync(customer, ct);
    }

    // Cập nhật các trường được gửi và làm mới dấu quyền nếu trạng thái đổi.
    public async Task<Result<CustomerResponse>> UpdateAsync(long id, UpdateCustomerRequest req, CancellationToken ct)
    {
        // Hồ sơ và số đăng nhập được ghi trong cùng một giao dịch.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Đọc hồ sơ khách hàng cùng danh sách thú cưng.
        var customer = await db.Customers.Include(x => x.Pets).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (customer is null)
            return Result<CustomerResponse>.NotFound("Customer not found");

        // Áp dụng các trường được gửi và đổi dấu quyền khi trạng thái thay đổi.
        customer.Gender = req.Gender ?? customer.Gender;
        customer.DateOfBirth = req.DateOfBirth ?? customer.DateOfBirth;
        if (req.Status is { } status && status != customer.Status)
        {
            customer.Status = status;
            customer.AccessStamp = Guid.NewGuid();
        }
        customer.FullName = req.FullName?.Trim() ?? customer.FullName;
        customer.Phone = req.Phone is null ? customer.Phone : CustomerContact.NormalizePhone(req.Phone);
        customer.AvatarUrl = req.AvatarUrl?.Trim() ?? customer.AvatarUrl;
        if (!string.IsNullOrWhiteSpace(req.Note))
            customer.Note = req.Note;
        if (req.HasEmail)
            customer.Email = CustomerContact.NormalizeEmail(req.Email);
        // Ghi thời điểm sửa rồi lưu hồ sơ.
        customer.UpdatedAt = DateTime.UtcNow;

        var saved = await SaveAsync(customer, ct);
        if (saved.Status != ResultStatus.Success)
            return saved;
        // D-17: khách đăng nhập bằng số điện thoại hồ sơ nên số đăng nhập phải đổi theo.
        if (req.Phone is not null &&
            !await loginPhones.TryChangeForCustomerAsync(id, customer.Phone, transaction.GetDbTransaction(), ct))
            return Result<CustomerResponse>.Duplicate("phone", "Số điện thoại đang là số đăng nhập của tài khoản khác.");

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
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: CustomerConfiguration.UniquePhoneIndex or CustomerConfiguration.UniqueEmailIndex
        } postgres)
        {
            db.Entry(customer).State = EntityState.Detached;
            return postgres.ConstraintName == CustomerConfiguration.UniquePhoneIndex
                ? Result<CustomerResponse>.Duplicate("phone", "Số điện thoại đã được đăng ký.")
                : Result<CustomerResponse>.Duplicate("email", "Email đã được đăng ký.");
        }

        return Result<CustomerResponse>.Success(customer.Adapt<CustomerResponse>());
    }
}
