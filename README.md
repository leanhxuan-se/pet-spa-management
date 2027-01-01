# PetSpa Management API

Backend quản lý spa thú cưng, xây dựng bằng ASP.NET Core Minimal APIs, .NET 10, EF Core và PostgreSQL. API phục vụ ứng dụng WPF nằm ở repo riêng.

## Các module

| Module | Phạm vi | Schema PostgreSQL |
| --- | --- | --- |
| Auth | Đăng nhập bằng số điện thoại, JWT, kích hoạt tài khoản và đặt lại mật khẩu cho khách, quản trị tài khoản nhân viên | `petspa_auth` |
| Customer | Hồ sơ khách hàng, thú cưng và ghi chú chăm sóc | `customer` |
| Resource | Danh mục, dịch vụ và tùy chọn dịch vụ | `resource` |
| Booking | Tạo, tra cứu, cập nhật và theo dõi trạng thái lịch hẹn | `booking` |
| Operation | Phòng, nhân viên, ca làm, phiên dịch vụ, phân công và thông báo | `operation` |
| Billing | Lập và tra cứu hóa đơn, áp dụng giảm giá, ghi nhận thanh toán tiền mặt hoặc chuyển khoản | `billing` |

## Kiến trúc

PetSpa là một monolith phân module. `PetSpa.Api` khởi tạo ứng dụng, đăng ký module và cấu hình middleware. Mỗi module có project và `DbContext` riêng. Các module gọi nhau qua contract nội bộ. `PetSpa.SharedKernel` chứa các kiểu và contract dùng chung, gồm kết quả thao tác và định danh tài khoản.

```text
PetSpa.slnx
openapi.yaml
src/
├── PetSpa.Api/                 # Host API, Swagger và cấu hình
├── PetSpa.Modules/
│   ├── Auth/
│   ├── Billing/
│   ├── Booking/
│   ├── Customer/
│   ├── Operation/
│   └── Resource/
└── PetSpa.SharedKernel/
tests/
├── PetSpa.ArchitectureTests/
├── PetSpa.ServerTests/
├── PetSpa.UnitTests/
└── run-tests.ps1
docs/
├── Base/                       # ERD, quy tắc nghiệp vụ, use case, sơ đồ trình tự (bản 4.0)
├── coding-convention.md
├── database.md
├── decisions.md
├── huong-dan-nguoi-moi.md
├── pre-deploy-report.md
├── wpf-client-contract.md
└── plans/
```

Trong từng module, `Endpoints` chứa route và kiểu dữ liệu HTTP. `Application` chứa xử lý nghiệp vụ và các giao diện mà ca sử dụng cần. `Domain` chứa thực thể và kiểu nghiệp vụ. `Contracts` chứa giao diện và DTO dành cho module khác. `Infrastructure/Persistence` chứa EF Core, migration và repository. Tệp `<TênModule>Module.cs` là điểm đăng ký thành phần của module.

## Chạy cục bộ

Cài .NET 10 SDK. Để gọi API đọc hoặc ghi dữ liệu, cần thêm một database PostgreSQL cục bộ hoặc trên Supabase. Chạy các lệnh PowerShell từ thư mục gốc của repo.

1. Tạo tệp cấu hình nếu chưa có.

   ```powershell
   if (-not (Test-Path src/PetSpa.Api/appsettings.json)) {
       Copy-Item src/PetSpa.Api/appsettings.example.json src/PetSpa.Api/appsettings.json
   }
   ```

2. Điền `ConnectionStrings:DefaultConnection` và `Jwt:SigningKey` (tối thiểu 32 byte). Nên để hai giá trị bí mật này trong user-secrets thay vì `appsettings.json`:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=...;Password=..." --project src/PetSpa.Api
   dotnet user-secrets set "Jwt:SigningKey" "<chuỗi ngẫu nhiên ít nhất 32 byte>" --project src/PetSpa.Api
   ```

   Trên server, dùng biến môi trường (`ConnectionStrings__DefaultConnection`, `Jwt__SigningKey`) hoặc App Settings của Azure. `appsettings.json` đã bị Git bỏ qua, nhưng không nên giữ secret thật trong đó lâu dài.
   Tính năng gợi ý dịch vụ dùng Gemini. Tạo khóa trong [Google AI Studio](https://aistudio.google.com), giới hạn khóa chỉ dùng cho Gemini API, rồi lưu như sau. Không có khóa thì ứng dụng vẫn chạy, chỉ `POST /api/services/suggestions` trả 503.

   ```powershell
   dotnet user-secrets set "Gemini:ApiKey" "<khóa Gemini>" --project src/PetSpa.Api
   ```

3. [Áp dụng migration](#khởi-tạo-cơ-sở-dữ-liệu) nếu cần sử dụng các API truy cập dữ liệu. `GET /health` có thể chạy trước bước này, miễn là ứng dụng đã có cấu hình kết nối và JWT hợp lệ.
4. Khởi động ứng dụng.

   ```powershell
   dotnet run --project src/PetSpa.Api/PetSpa.Api.csproj --launch-profile http
   ```

5. Từ một cửa sổ PowerShell khác, kiểm tra `/health` trả `200 OK` và `{"status":"ok"}`. `/health/ready` chạy thử một câu lệnh trên PostgreSQL và trả `503` nếu không kết nối được.

   ```powershell
   curl.exe -i http://localhost:5052/health
   curl.exe -i http://localhost:5052/health/ready
   ```

CORS chỉ cần cho client chạy trong trình duyệt; WPF không bị CORS chặn. Ở Development mọi nguồn đều được phép. Ở môi trường khác chỉ các nguồn trong `Cors:AllowedOrigins`.

Log dùng console mặc định của ASP.NET Core. Mỗi request ghi một dòng gồm phương thức, đường dẫn, mã trạng thái và thời gian xử lý ([RequestLogging.cs](src/PetSpa.Api/Composition/RequestLogging.cs)); không ghi body, query string, số điện thoại hay mật khẩu. `traceId` trong ProblemDetails là mã của request, dùng để tìm dòng log tương ứng.

Ở môi trường Development, mở Swagger UI tại `http://localhost:5052/swagger` hoặc lấy JSON OpenAPI tại `http://localhost:5052/openapi/v1.json`. WPF dùng `http://localhost:5052` làm URL gốc khi chạy cùng máy theo profile HTTP. Có thể thử các request bằng [PetSpa.Api.http](src/PetSpa.Api/PetSpa.Api.http).

## Khởi tạo cơ sở dữ liệu

Bộ migration tạo sáu schema trong database mới và quản lý lịch sử riêng cho từng module. Database đã dùng bộ migration hiện hành có thể áp dụng tiếp các migration đang chờ. Nếu database dùng lịch sử từ trước khi gộp migration, sao lưu và kiểm tra phương án chuyển dữ liệu trên bản phục hồi trước khi chạy trên database đích.

Nếu chưa có EF CLI, cài bằng `dotnet tool install --global dotnet-ef --version 10.0.13`. Chạy các lệnh sau với tài khoản PostgreSQL có quyền tạo schema và bảng. Booking chạy trước Operation vì migration Operation sử dụng bảng của Booking.

```powershell
$api = 'src/PetSpa.Api/PetSpa.Api.csproj'
dotnet build $api
if ($LASTEXITCODE -ne 0) { throw 'Build API thất bại.' }

foreach ($module in 'Auth', 'Billing', 'Booking', 'Customer', 'Operation', 'Resource') {
    dotnet ef database update --no-build --project "src/PetSpa.Modules/$module/PetSpa.Modules.$module.csproj" --startup-project $api --context "${module}DbContext"
    if ($LASTEXITCODE -ne 0) { throw "Migration $module thất bại." }
}
```

### Tài khoản quản trị ban đầu

- Nếu database đã có admin, thử `POST /api/auth/login` bằng tài khoản đó và xác nhận phản hồi `200` có `role: "admin"`.
- Với database demo trống đã áp dụng migration, dùng [hướng dẫn nạp dữ liệu mẫu](tests/README.md#dữ-liệu-mẫu-để-thử-api-thủ-công) để tạo các tài khoản thử nghiệm. Với database dùng thật, người vận hành tạo hồ sơ `ADMIN` với trạng thái `ACTIVE` trong `operation.staff` và tài khoản tương ứng trong `petspa_auth.accounts` trong một giao dịch. Dùng truy vấn tham số hóa để lưu `staff_id`, `login_phone` đã chuẩn hóa và `password_hash` do `PasswordHasher<T>` của ASP.NET Core tạo từ mật khẩu riêng.

## Cấu hình trên Azure App Service

`dotnet publish` loại các tệp `appsettings*.json` khỏi gói API. Đặt các giá trị sau trong **App settings** của Web App:

| Tên | Giá trị |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`. API lấy IP thật của client từ proxy của Azure. Thiếu giá trị này thì mọi người dùng chung hạn mức 30 lần đăng nhập mỗi phút. |
| `ConnectionStrings__DefaultConnection` | Chuỗi kết nối PostgreSQL. Với Supabase, dùng session pooler (cổng 5432) và thêm `Maximum Pool Size=12`: pooler mặc định chỉ có 15 kết nối, còn Npgsql mặc định mở tới 100. |
| `Jwt__Issuer`, `Jwt__Audience` | Như khi chạy cục bộ. |
| `Jwt__SigningKey` | Khóa ngẫu nhiên riêng cho môi trường này, ít nhất 32 byte. |
| `Gemini__ApiKey` | Chỉ cần khi dùng gợi ý dịch vụ. |
| `Cors__AllowedOrigins__0` | Chỉ cần khi có client chạy trong trình duyệt. |

Bật **HTTPS Only** cho Web App và dùng `/health/ready` làm đường dẫn **Health check**. App Service tự lưu khóa Data Protection cho mã kích hoạt và mã đặt lại mật khẩu; mỗi deployment slot có bộ khóa riêng, nên mã cấp trước khi đổi slot phải cấp lại. Trên Linux, App Service đổi dấu chấm trong tên App setting thành `_`, nên không đặt được `Logging__LogLevel__Microsoft.AspNetCore`; API tự tắt dòng log có query string.

Trước khi deploy, sao lưu database rồi [áp dụng migration](#khởi-tạo-cơ-sở-dữ-liệu). Quay lui bằng cách phục hồi bản sao lưu, không dùng `Down()` của migration.

### Deploy lên Web App

Cài [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli-windows) rồi chạy từ thư mục gốc. Xem tên Web App và resource group ở trang **Overview** của Web App trên Azure Portal.

```powershell
dotnet publish src/PetSpa.Api -c Release -o artifacts/publish
tar.exe -a -c -f artifacts/petspa-api.zip -C artifacts/publish .
az login
az webapp deploy --resource-group <resource-group> --name <web-app> --src-path artifacts/petspa-api.zip --type zip
```

Xóa `artifacts/publish` trước khi publish lại để gói không lẫn tệp cũ. Dùng `tar.exe` thay cho `Compress-Archive` vì bản có sẵn trong Windows PowerShell 5.1 ghi đường dẫn bằng dấu `\`, có thể giải nén sai trên Linux.

Nếu mọi đường dẫn trả `403` với trang "This web app is stopped", bấm **Start** ở trang Overview hoặc chạy `az webapp start`. Nếu app tự dừng lại, kiểm tra mục **Quotas** của gói Free.

## Kiểm thử

Chạy từ thư mục gốc bằng PowerShell. Chế độ nhanh chạy Unit Test và Architecture Test, gồm ranh giới module và layer.

```powershell
./tests/run-tests.ps1 -Quick
```

Đặt `PETSPA_TEST_CONNECTION` trỏ đến database PostgreSQL thử nghiệm trống rồi chạy `./tests/run-tests.ps1` để chạy đủ tám hạng mục P0. Thêm `-Coverage` để ghi báo cáo độ bao phủ. Bộ test dùng xUnit v3 và chạy được bằng `dotnet test`. [Hướng dẫn kiểm thử](tests/README.md)

## Định dạng lỗi

Mọi lỗi 4xx và 5xx đều trả `application/problem+json` theo RFC 9457 với cùng một cấu trúc, ở mọi module:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "detail": "Tên không được để trống.",
  "code": "ValidationFailed",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "errors": { "fullName": ["Tên không được để trống."] }
}
```

- `detail` là thông điệp tiếng Việt để hiển thị cho người dùng.
- `code` là mã ổn định để client rẽ nhánh xử lý. Các giá trị: `ValidationFailed`, `InvalidTimeRange`, `Inactive`, `Unauthorized`, `Forbidden`, `ResourceNotFound`, `Conflict`, `Duplicate`, `Unprocessable`, `RateLimited`, `TemporaryFailure`, `InternalError`.
- `errors` chỉ có khi lỗi gắn với trường cụ thể.
- `traceId` dùng để đối chiếu log server.

Lỗi 401, 403 và 429 do tầng xác thực hay giới hạn tần suất trả ra cũng có body này. Lỗi ngoài dự kiến trả 500 mà không lộ stack trace, SQL hay secret. Database tạm không khả dụng (mất kết nối, timeout, lỗi PostgreSQL loại tạm thời) trả 503 với `code` là `TemporaryFailure`. Lỗi ràng buộc dữ liệu mà module chưa bắt riêng không phải lỗi tạm thời: trùng unique trả 409 `Duplicate`, vi phạm khóa ngoại trả 409 `Conflict`, thiếu giá trị bắt buộc, sai check hoặc quá độ dài trả 400 `ValidationFailed`.

Body có trường ngoài hợp đồng, sai kiểu hoặc sai cú pháp JSON trả 400, và `errors` nêu tên trường bị từ chối.

Về validation ở server:
- Kiểm tra hình dạng dữ liệu (bắt buộc, độ dài, khoảng giá trị) viết bằng FluentValidation và gắn vào tuyến bằng `.WithValidation<TRequest>()`. Validator được đăng ký bằng `AddValidatorsFromAssemblyContaining`.
- Kiểm tra cần dữ liệu trong database (trùng tên, trạng thái, khả dụng, chủ sở hữu) nằm trong service.

Ở server, service trả `Result<T>` và endpoint gọi `ToHttpResult()` trong `PetSpa.SharedKernel.Http`. Lỗi tự tạo ở endpoint dùng `ApiProblems`. Không trả lỗi bằng `Results.BadRequest(new { message })` hay dictionary thô.

## Hóa đơn và thanh toán

- Lễ tân hoặc quản lý chốt lịch sang `COMPLETED` rồi gọi `POST /api/invoices` với `bookingId`. Gửi lại yêu cầu trả hóa đơn đang hiệu lực.
- Lễ tân hoặc quản lý đặt số tiền giảm qua `PATCH /api/invoices/{id}` với `{ "discountAmount": ... }` khi hóa đơn còn `UNPAID`. Hóa đơn có tổng bằng 0 chuyển sang `PAID` ngay mà không cần ghi nhận thanh toán.
- Lễ tân hoặc quản lý ghi nhận số tiền đã nhận qua `POST /api/invoices/{id}/payments`. Giao dịch ghi thanh toán đồng thời chuyển hóa đơn sang `PAID`; lịch giữ `COMPLETED`. Gửi lại khi hóa đơn đã `PAID` trả 409 và không ghi thêm lần thu.
- Tra cứu theo lịch, trạng thái và thời gian qua `GET /api/invoices`. Chi tiết dòng dịch vụ và khoản thu có tại `GET /api/invoices/{id}`.

## Tài liệu

- [Hợp đồng OpenAPI](openapi.yaml)
- [Hợp đồng API cho client WPF](docs/wpf-client-contract.md): đăng nhập, lỗi, hỏi lại định kỳ, thử lại khi lỗi, phân trang và luồng quầy
- [Tài khoản quản trị ban đầu](#tài-khoản-quản-trị-ban-đầu)
- [Các quyết định lệch so với thiết kế gốc](docs/decisions.md)
- [Các thay đổi API dự kiến](docs/plans/api-changes.md)
- [Hướng dẫn cho người mới](docs/huong-dan-nguoi-moi.md)
- [Quy ước viết code](docs/coding-convention.md)
- [Cơ sở dữ liệu](docs/database.md): sơ đồ, từng bảng và script tạo schema
- [Báo cáo kiểm tra trước khi deploy](docs/pre-deploy-report.md)
- Thiết kế bản 4.0: [ERD](docs/Base/02_ERD_v4.md), [Quy tắc nghiệp vụ](docs/Base/03_Quy_tac_nghiep_vu_v4.md), [Use Case](docs/Base/UseCase_v4.md), [sơ đồ trình tự](docs/Base/PetSpa_Sequence_Diagrams_Editable.md)
