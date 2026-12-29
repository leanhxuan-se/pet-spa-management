// Xử lý tra cứu và cập nhật hồ sơ khách hàng.
using Mapster;
using Microsoft.EntityFrameworkCore.Storage;
using PetSpa.Modules.Customer.Application.Abstractions;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using CustomerTable = PetSpa.Modules.Customer.Domain.Entities.Customer;
using PetSpa.SharedKernel.Domain;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Customer.Application.Services;

internal sealed class CustomerService(
    ICustomerRepository repository, IAccountLoginPhones loginPhones) : ICustomerService
{
    // Đọc khách hàng ACTIVE; keyword khớp một phần họ tên (không phân biệt hoa thường) hoặc một phần số điện thoại.
    public async Task<Result<CursorPage<CustomerResponse>>> GetAsync(string? keyword, PageWindow window, CancellationToken ct)
    {
        // 1. Kiểm tra từ khóa. Từ khóa trông như số điện thoại thì tìm cả theo số, ngược lại chỉ tìm theo tên.
        string? name = null;
        string? phoneDigits = null;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            name = keyword.Trim().Normalize();
            if (name.Length > CustomerContact.FullNameMaxLength || name.Contains('\0'))
                return Result<CursorPage<CustomerResponse>>.BadRequest("keyword",
                    $"Từ khóa phải là văn bản hợp lệ tối đa {CustomerContact.FullNameMaxLength} ký tự.");
            phoneDigits = CustomerContact.PhoneSearchDigits(name);
        }

        // 2. Đọc một trang; trang rỗng vẫn là kết quả hợp lệ (200 với items rỗng).
        var customers = await repository.GetPageAsync(name, phoneDigits, window, ct);
        return Result<CursorPage<CustomerResponse>>.Success(CursorPaging.ToPage(customers, window));
    }

    // Đọc khách hàng theo mã và trả kết quả tìm thấy.
    public async Task<Result<CustomerResponse>> GetByIdAsync(long id, CancellationToken ct)
    {
        var customer = await repository.GetByIdAsync(id, ct);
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
        repository.Add(customer);

        // 2. Lưu; trùng số điện thoại hoặc email thì trả lỗi trùng.
        return await SaveAsync(customer, ct);
    }

    // Cập nhật các trường được gửi và làm mới dấu quyền nếu trạng thái đổi.
    public async Task<Result<CustomerResponse>> UpdateAsync(long id, UpdateCustomerRequest req, CancellationToken ct)
    {
        // 1. Mở giao dịch: hồ sơ (Customer) và số đăng nhập (Auth) phải đổi cùng nhau.
        await using var transaction = await repository.BeginWriteAsync(ct);

        // 2. Đọc hồ sơ khách hàng cùng danh sách thú cưng.
        var customer = await repository.GetTrackedAsync(id, ct);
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
        => await repository.SaveAsync(customer, ct) switch
        {
            CustomerSaveResult.DuplicatePhone => Result<CustomerResponse>.Duplicate("phone", "Số điện thoại đã được đăng ký."),
            CustomerSaveResult.DuplicateEmail => Result<CustomerResponse>.Duplicate("email", "Email đã được đăng ký."),
            _ => Result<CustomerResponse>.Success(customer.Adapt<CustomerResponse>())
        };
}
