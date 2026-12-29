# PetSpa: Coding Convention

| | |
|---|---|
| **Phạm vi** | Backend .NET 10 (ASP.NET Core Minimal API, EF Core, PostgreSQL) |
| **Nhóm** | Lê Anh Xuân · Đỗ Hoàng Huy · Bùi Phạm Hồng Kha |
| **Phiên bản** | 0.1 (bản nháp chờ duyệt), 25/12/2026 |

Quy tắc áp dụng cho **mã mới và mã được sửa**. Phần mã cũ chưa khớp được liệt kê ở [mục 11](#11-mã-hiện-có-chưa-khớp).

## 1. Nguyên tắc chung

1. Rõ ràng hơn ngắn gọn. Chỉ thêm lớp trừu tượng khi đã có nhu cầu thật.
2. Mỗi quy tắc nghiệp vụ và mỗi dữ liệu có đúng một nơi sở hữu.
3. Sửa theo phong cách của tệp đang sửa. Không định dạng lại phần không liên quan.
4. Đổi hành vi thì cập nhật test và tài liệu trong cùng PR.

## 2. Kiến trúc

### 2.1. Cấu trúc module

```text
src/PetSpa.Modules/<Module>/
├── <Module>Module.cs      # Đăng ký DI và endpoint
├── Contracts/             # Interface, DTO cho module khác dùng
├── Domain/                # Entities, Enums, Exceptions
├── Application/           # Services, Abstractions, Dtos, Validators
├── Endpoints/             # Route, Requests, Responses
└── Infrastructure/        # Persistence (DbContext, Configurations, Repositories, Migrations), Services
```

### 2.2. Phụ thuộc giữa các layer

| Layer | Không được dùng |
|---|---|
| Domain | Layer khác, module khác, ASP.NET Core, EF Core, Npgsql |
| Contracts | Layer khác ngoài Domain |
| Application | Infrastructure |
| Endpoints | Infrastructure (đi qua Application) |

### 2.3. Phụ thuộc giữa các module

| Module | Được tham chiếu |
|---|---|
| Auth, Customer, Resource | SharedKernel |
| Booking | SharedKernel, Customer, Resource |
| Billing | SharedKernel, Booking, Resource |
| Operation | SharedKernel, Booking, Billing, Resource |

- Gọi module khác **chỉ qua `Contracts`**. Ngoại lệ: Operation được dùng `BookingStatus`, `BookingDetailStatus`.
- Mỗi module chỉ ghi vào schema của mình.
- `PetSpa.ArchitectureTests` kiểm tra tự động mục 2.2 và 2.3.

## 3. Đặt tên

### 3.1. C#

| Đối tượng | Quy tắc | Ví dụ |
|---|---|---|
| Class, record, method, property, hằng | PascalCase | `CategoryService`, `CategoryNameMaxLength` |
| Interface | `I` + PascalCase | `ICategoryRepository` |
| Tham số, biến cục bộ | camelCase | `connectionString` |
| Field private | camelCase, không tiền tố | `specialNote` |
| Method bất đồng bộ | Hậu tố `Async` | `GetByIdAsync` |
| `CancellationToken` | Tên `ct`, đứng sau các tham số bắt buộc | `GetByIdAsync(id, ct)` |
| Enum | Kiểu PascalCase, giá trị UPPER_SNAKE_CASE | `BookingStatus.PENDING` |

### 3.2. Hậu tố theo vai trò

| Vai trò | Tên |
|---|---|
| Nghiệp vụ / truy cập dữ liệu | `XxxService` / `XxxRepository` |
| Cấu hình EF / DbContext | `XxxConfiguration` / `XxxDbContext` |
| Endpoint | `XxxEndpoints` |
| Dữ liệu HTTP | `CreateXxxRequest`, `UpdateXxxRequest`, `XxxResponse` |
| Dữ liệu nội bộ / kiểm tra | `XxxDto` / `<Request>Validator` |
| Contract giữa module | `I<Module>Module` |

Một tệp chứa một kiểu chính, tên tệp trùng tên kiểu. Được gộp các kiểu nhỏ cùng chủ đề (ví dụ các validator của một module).

### 3.3. Database và API

| Đối tượng | Quy tắc | Ví dụ |
|---|---|---|
| Schema, bảng, cột | snake_case | `booking.booking_details` |
| Khóa chính, khóa ngoại | `id`, `<bảng>_id` | `room_id` |
| Thời điểm | Hậu tố `_at` | `created_at` |
| Ràng buộc | `ck_`, `fk_`, `ix_`, `ux_` + bảng + ý nghĩa | `ck_room_status` |
| Route | `/api/<danh-từ-số-nhiều>`, kebab-case | `/api/service-sessions/{id}` |
| JSON | camelCase, enum là chuỗi | `{ "unitPrice": 120000 }` |

## 4. Định dạng mã

- Thụt lề 4 khoảng trắng, không dùng tab. UTF-8.
- Dấu `{` xuống dòng riêng (Allman).
- Namespace dạng file-scoped: `namespace PetSpa.Modules.Resource.Endpoints;`
- Bật `Nullable` và `ImplicitUsings`. Build không có warning mới.
- Dùng `var` khi kiểu đã rõ từ vế phải.
- Ưu tiên primary constructor cho dependency: `class CategoryService(ICategoryRepository repository)`.
- Mặc định `internal`. Chỉ `public` khi project khác cần dùng.
- Dòng dài quá khoảng 120 ký tự thì xuống dòng.
- Không để `using` thừa, mã bị comment, mã chết.

## 5. Comment

- Viết bằng **tiếng Việt**; tên định danh bằng tiếng Anh.
- Đầu tệp: một dòng mô tả trách nhiệm của tệp.
- Trên mỗi method: một dòng nói method làm gì.
- Method nhiều bước: đánh số `// 1.`, `// 2.`
- Comment giải thích **lý do** và quy tắc nghiệp vụ (kèm mã: `OPS-11`, `BR-BILL-04`, `D-24`), không diễn lại câu lệnh.

```csharp
// Xử lý tra cứu, tạo, sửa và ngừng sử dụng danh mục dịch vụ.
public class CategoryService(ICategoryRepository repository)
{
    // Yêu cầu chuyển sang không hoạt động cho danh mục dịch vụ.
    public async Task<Result<bool>> DeleteAsync(long id, CancellationToken ct)
    {
        // 1. Lấy thông tin danh mục.
        var category = await repository.GetByIdAsync(id, ct);
        if (category is null)
            return Result<bool>.NotFound("Không tìm thấy danh mục.");
        // ...
    }
}
```

## 6. Quy tắc theo layer

### 6.1. Endpoints
- Chỉ đọc request, gọi service, chuyển kết quả sang HTTP. Không truy vấn database.
- Mỗi route khai báo quyền bằng `AllowAnonymous()` hoặc chính sách trong `AuthorizationPolicies`. Không dùng `RequireRole`, lambda, `RequireAuthorization()` rỗng.
- Khai báo `WithName`, `WithTags`, `Produces...` để OpenAPI đúng.
- Cập nhật dùng `PATCH` một phần: trường không gửi thì giữ nguyên.
- Danh sách có thể lớn phải phân trang bằng cursor, trả `{ items, nextCursor }`.

### 6.2. Application
- Service chứa nghiệp vụ, trả `Result<T>`. Không ném exception cho lỗi nghiệp vụ đã lường trước.
- Truy cập dữ liệu qua interface trong `Application/Abstractions`.

### 6.3. Domain và Infrastructure
- Quy tắc chỉ cần dữ liệu của entity thì đặt trong entity.
- Ánh xạ bằng `IEntityTypeConfiguration<T>`, khai báo rõ tên cột, kiểu, độ dài, ràng buộc.
- Truy vấn chỉ đọc dùng `AsNoTracking()`. Tránh truy vấn trong vòng lặp (N+1).
- Nhiều thao tác ghi phải cùng thành công thì dùng transaction.

## 7. Kiểm tra dữ liệu và lỗi

| Loại kiểm tra | Đặt ở |
|---|---|
| Hình dạng: bắt buộc, độ dài, khoảng giá trị | FluentValidation, gắn `.WithValidation<TRequest>()` |
| Cần database: trùng, tồn tại, trạng thái, chủ sở hữu | Service |
| Chốt chặn cuối | `UNIQUE`, `CHECK`, `FK` trong database |

- Mọi lỗi trả `application/problem+json`, qua `ToHttpResult()` hoặc `ApiProblems`. Không tự tạo object lỗi.
- Thông điệp cho người dùng bằng tiếng Việt. Không lộ stack trace, SQL, secret.

## 8. Dữ liệu, thời gian, bảo mật

- Thời điểm lưu UTC (`timestamptz`). So với giờ ca làm (giờ Việt Nam) phải qua `BusinessTime`.
- Tiền dùng `decimal` / `numeric(18,2)`. Không dùng `float`, `double`.
- Không xóa cứng dữ liệu có lịch sử; chuyển `INACTIVE` hoặc `CANCELLED`.
- Đổi schema bằng **migration mới**. Không sửa migration đã merge. Cập nhật [database.md](database.md).
- Không commit secret. Dùng user-secrets hoặc biến môi trường.
- Không ghi log mật khẩu, token, số điện thoại, body request.
- Kiểm tra quyền sở hữu ở server, không tin ID client gửi.

## 9. Kiểm thử

- Quy tắc nghiệp vụ mới hoặc sửa lỗi phải có test.
- Tên test là câu mô tả hành vi, phân cách bằng `_`: `Active_invoice_excludes_cancelled_and_other_bookings`.
- Dùng `[Theory]` cho nhiều bộ dữ liệu cùng một quy tắc.
- Chạy trước khi mở PR:

```powershell
./tests/run-tests.ps1 -Quick
```

## 10. Git

| Việc | Quy tắc |
|---|---|
| Nhánh | `feat/<tên-ngắn>`, `fix/<tên-ngắn>`, `docs/<tên-ngắn>`, tách từ `dev` |
| Commit | `<type>(<module>): <mô tả tiếng Anh>`; type: `feat`, `fix`, `refactor`, `test`, `docs`, `chore` |
| Pull request | Vào `dev`; CI xanh; ít nhất 1 thành viên khác duyệt |
| `main` | Chỉ nhận bản ổn định từ `dev` |

Ví dụ: `feat(booking): add service incident reporting`

**Checklist PR**
- [ ] Build và test đạt
- [ ] Đúng ranh giới layer, module
- [ ] Route mới có chính sách phân quyền
- [ ] Đổi schema có migration và cập nhật `database.md`
- [ ] Đổi API có cập nhật `openapi.yaml`
- [ ] Không có secret, không có mã thừa

## 11. Mã hiện có chưa khớp

Sửa dần khi chạm tới tệp, không mở PR chỉ để đổi hàng loạt.

| Hiện trạng | Quy tắc | Mục |
|---|---|---|
| Nhiều tệp ở Operation, Customer, Booking, Resource dùng `namespace { }` | File-scoped | 4 |
| Có `ResourceResult<T>`, `BookingResult<T>`, `BookingContractResult<T>` | `Result<T>` | 6.2 |
| `RoomService.GetAllRoom`, `CreateRoom`... thiếu hậu tố | `Async` | 3.1 |
| `RoomEndpoint`, `StaffEndpoint`... số ít | `XxxEndpoints` | 3.2 |
| `PetDTO.cs` | `PetDto` | 3.2 |
| Tham số `ConnectionString`, `Builder` viết hoa | camelCase | 3.1 |
| Phần lớn class ở Resource để `public` | Mặc định `internal` | 4 |
| Một số service Auth, Customer, Operation dùng thẳng Infrastructure | Qua `Abstractions` | 2.2 |
| Một số tệp (phần lớn ở Billing) thiếu comment đầu tệp | Có mô tả đầu tệp | 5 |
| Index, khóa do EF sinh tên `IX_`, `PK_`, `FK_` | Tiền tố thường cho ràng buộc đặt mới | 3.3 |
| Cột `"Id"` ở `customer`, `pet` | `id` (giữ nguyên, không đổi tên) | 3.3 |
| `booking_time`, `check_in`, `check_out`, `locked_until_utc` | Cột mới dùng hậu tố `_at` | 3.3 |
