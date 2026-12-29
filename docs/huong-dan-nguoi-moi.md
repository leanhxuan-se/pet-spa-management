# Hướng dẫn cấu trúc PetSpa cho người mới

Tài liệu gồm hai phần: **phần A** đọc một lần để hiểu cách dự án tổ chức; **phần B** là danh mục tra cứu từng file và từng hàm.

# Phần A. Hiểu dự án trong 10 phút

## 1. Dự án làm gì?

Đây là **backend** (phần máy chủ) quản lý một spa thú cưng. Nó không có giao diện: ứng dụng WPF ở repo khác gửi yêu cầu HTTP, backend xử lý và trả JSON. Công nghệ: C#, .NET 10, ASP.NET Core Minimal API, Entity Framework Core (thư viện đọc/ghi database), PostgreSQL.

## 2. Hình dung dự án như một cửa hàng

| Module | Giống như | Lo việc gì |
| --- | --- | --- |
| **Auth** | Bảo vệ | Đăng nhập, cấp "thẻ ra vào" (token JWT), mật khẩu |
| **Customer** | Sổ khách hàng | Hồ sơ khách và thú cưng |
| **Resource** | Bảng giá | Danh mục, dịch vụ, tùy chọn (theo loài, cân nặng), gợi ý bằng AI |
| **Booking** | Sổ đặt lịch | Lịch hẹn và các dịch vụ trong lịch |
| **Operation** | Quản đốc xưởng | Phòng, nhân viên, ca làm, thực hiện dịch vụ, thông báo |
| **Billing** | Thu ngân | Hóa đơn, giảm giá, thanh toán |

Kiểu tổ chức này gọi là **monolith phân module**: chạy như một ứng dụng, nhưng code chia thành các "phòng ban" riêng. Mỗi module có project riêng và vùng bảng (schema) riêng trong database.

## 3. Cây thư mục

```text
pet-spa-management/
├── PetSpa.slnx              Danh sách các project (mở file này bằng IDE)
├── src/
│   ├── PetSpa.Api/          Cửa chính: khởi động ứng dụng, lắp các module vào
│   ├── PetSpa.Modules/      Nghiệp vụ, chia 6 module
│   └── PetSpa.SharedKernel/ Đồ dùng chung: kết quả, lỗi, phân trang, quyền, giờ giấc
├── tests/                   Unit test, Architecture test, Server test
├── docs/                    Tài liệu
├── openapi.yaml             Bản mô tả toàn bộ API
├── Dockerfile, compose.yaml Chạy bằng Docker
└── .github/workflows/ci.yml Tự động build và test khi push / mở PR
```

## 4. Bên trong mỗi module: 4 tầng

| Thư mục | Vai trò | Ví dụ đời thường |
| --- | --- | --- |
| `Endpoints/` | Nhận yêu cầu HTTP, trả phản hồi. `Requests/` là dữ liệu vào, `Responses/` là dữ liệu ra | Quầy tiếp tân |
| `Application/` | Xử lý nghiệp vụ. `Services/` làm việc chính, `Validators/` kiểm tra dữ liệu, `Abstractions/` là "bản hứa" (interface), `Dtos/` là gói dữ liệu nội bộ | Người xử lý hồ sơ |
| `Domain/` | Các "đồ vật" của nghiệp vụ: `Entities/` (Booking, Pet...) và `Enums/` (trạng thái) | Mẫu hồ sơ |
| `Infrastructure/` | Nói chuyện với bên ngoài: database (`Persistence/`), token, Gemini | Kho và điện thoại |

Thêm hai thứ:

- `Contracts/`: "cửa sổ" để **module khác** hỏi mình. Module không được thò tay vào bảng của module khác.
- `<Tên>Module.cs`: đăng ký mọi thành phần của module vào ứng dụng.

Không phải module nào cũng đủ các thư mục.

## 5. Một yêu cầu đi qua code thế nào?

Ví dụ xem một hóa đơn, `GET /api/invoices/15`:

```text
Ứng dụng WPF
  → Program.cs                      middleware: ghi log, bắt lỗi, kiểm tra đăng nhập và quyền
  → BillingEndpoints.GetAsync       "quầy tiếp tân": nhận mã 15
  → BillingService.GetAsync         xử lý nghiệp vụ
  → BillingRepository.GetAsync      câu truy vấn database
  → BillingDbContext → PostgreSQL
  ← Result<InvoiceDto>              thành công hay lỗi gì
  ← ToHttpResult()                  đổi thành mã HTTP (200, 404...) và JSON
```

Nhớ chuỗi **Endpoint → Service → Repository → Database** là đọc được hầu hết code. Đăng ký "ai dùng ai" nằm trong `<Tên>Module.cs` (gọi là dependency injection: lớp chỉ khai báo mình cần gì, hệ thống tự đưa vào).

Service không gọi thẳng `DbContext` mà đi qua interface trong `Application/Abstractions/`; test kiến trúc báo lỗi nếu làm khác. Chỉ các lớp trong `Infrastructure/` được dùng `DbContext`.

## 6. Các module nhờ nhau

```text
Booking   → hỏi Customer (khách, thú cưng), Resource (giá dịch vụ)
Operation → hỏi Booking, Billing, Resource
Billing   → hỏi Booking, Resource
Auth      ↔ Customer, Operation   qua interface trong SharedKernel
```

`PetSpa.ArchitectureTests` sẽ báo lỗi nếu bạn gọi sai ranh giới.

## 7. Một ngày ở spa, theo trạng thái

| Bước | Ai làm | Điều gì xảy ra |
| --- | --- | --- |
| 1. Đặt lịch | Lễ tân | Lịch `PENDING`, giá được chốt tại lúc đặt |
| 2. Khách đến (check-in) | Lễ tân | Lịch `CONFIRMED` |
| 3. Bàn giao | Lễ tân | Mỗi dịch vụ thành một phiên `WAITING` (có phòng, giờ) |
| 4. Phân công | Lễ tân / quản lý | Nhân viên nhận thông báo |
| 5. Làm dịch vụ | Nhân viên | Phiên `IN_PROGRESS` → `COMPLETED` (hoặc `INTERRUPTED` nếu có sự cố) |
| 6. Chốt lịch | Lễ tân | Lịch `COMPLETED` |
| 7. Thanh toán | Lễ tân | Hóa đơn `UNPAID` → `PAID` |

## 8. Muốn sửa gì thì tìm ở đâu?

| Bạn muốn | Mở |
| --- | --- |
| Thêm hoặc đổi đường dẫn API, quyền truy cập | `Endpoints/` của module |
| Đổi quy tắc nghiệp vụ | `Application/Services/` |
| Đổi điều kiện kiểm tra dữ liệu gửi lên | `Application/Validators/` (một số kiểm tra nằm trong Service) |
| Đổi câu truy vấn database | `Infrastructure/Persistence/Repositories/` |
| Thêm cột, bảng | `Domain/Entities/`, `Infrastructure/Persistence/`, rồi tạo migration |
| Đổi định dạng lỗi | `SharedKernel/Http/`, `Api/Composition/ErrorHandling.cs` |
| Hiểu vì sao code khác thiết kế | `docs/decisions.md` (các mục D-01...) |

## 9. Từ điển nhanh

- **Endpoint / route:** một địa chỉ API.
- **Middleware:** trạm kiểm soát mọi yêu cầu đều đi qua.
- **DTO:** gói dữ liệu để chuyển giữa các tầng.
- **Entity:** lớp C# ứng với một bảng.
- **Repository:** lớp chuyên truy vấn database.
- **Khóa hàng (`GetForUpdateAsync`, `Lock...Async`):** giữ một dòng trong database để yêu cầu khác phải chờ, tránh hai người cùng sửa (D-28).
- **Migration:** kịch bản thay đổi cấu trúc database. Các file trong `Migrations/` do công cụ sinh ra, người mới chưa cần đọc.
- **`async` / `...Async`:** hàm chạy bất đồng bộ (chờ database mà không chặn máy chủ).
- **`CancellationToken ct`:** tín hiệu hủy khi client bỏ yêu cầu.

## 10. Nên đọc theo thứ tự nào?

1. `README.md` để chạy được dự án.
2. `src/PetSpa.Api/Program.cs`.
3. `SharedKernel/Application/Abstractions/Result.cs` và `Http/ResultHttpExtensions.cs`.
4. Trọn module **Resource** (dễ nhất), bắt đầu từ `CategoryEndpoints.cs`.
5. Customer → Booking → Billing → Auth → Operation (khó nhất).

# Phần B. Danh mục file và hàm

Mô tả lấy từ chú thích trong code (một số chỗ thiếu chú thích được bổ sung theo tên và nội dung hàm). Không liệt kê `Migrations/`. Các file interface trong `Application/Abstractions/` chỉ nêu vai trò; hàm của chúng xem ở lớp triển khai tương ứng.


## PetSpa.Api

### `Composition/`

- **[CorsRegistration.cs](../src/PetSpa.Api/Composition/CorsRegistration.cs)**: CORS chỉ cần cho client chạy trong trình duyệt; WPF gọi API trực tiếp nên không bị CORS chặn.
  - `AddPetSpaCors`: Development cho phép mọi nguồn để thử Swagger và công cụ cục bộ; môi trường khác chỉ cho các nguồn trong Cors:AllowedOrigins.
- **[ErrorHandling.cs](../src/PetSpa.Api/Composition/ErrorHandling.cs)**: Chuẩn hóa mọi phản hồi lỗi của API thành ProblemDetails có "code" và "traceId".
  - `AddPetSpaErrorHandling`: Đăng ký dịch vụ ProblemDetails và bộ xử lý ngoại lệ toàn cục.
  - `UsePetSpaErrorHandling`: Bắt ngoại lệ chưa xử lý và gắn ProblemDetails cho các mã lỗi không có nội dung (401, 403, 429...).
  - `DefaultDetail`: Thông điệp cho lỗi do middleware trả ra (xác thực, phân quyền, giới hạn tần suất), vốn không có nội dung.
  - `IsDatabaseUnavailable`: Lỗi kết nối, timeout hoặc lỗi PostgreSQL thuộc loại tạm thời (hết tài nguyên, deadlock...) mới được xem là tạm thời. PostgresException là lớp con của NpgsqlException: lỗi ràng buộc dữ liệu không được báo 503.
  - `ClassifyConstraintViolation`: Lỗi vi phạm ràng buộc dữ liệu chưa được module bắt riêng: trả 409 hoặc 400 thay vì 503/500.
  - `FindNpgsqlException`: Lần theo chuỗi ngoại lệ để tìm lỗi của PostgreSQL.
  - `TryHandleAsync`: Xử lý ngoại lệ chưa được bắt và ghi phản hồi lỗi.
  - `WriteBadRequestAsync`: Body JSON sai cú pháp, sai kiểu, thiếu trường bắt buộc hoặc có trường ngoài hợp đồng.
  - `FieldName`: "$.pet.weight" -> "pet.weight"; thiếu đường dẫn thì dùng "body".
  - `UnmappedProperty`: Lấy tên trường lạ mà client gửi thừa.
- **[HealthEndpoints.cs](../src/PetSpa.Api/Composition/HealthEndpoints.cs)**: Đăng ký tuyến kiểm tra tình trạng hoạt động của API.
  - `MapHealthEndpoint`: Đăng ký GET /health và /health/ready.
- **[OpenApiRegistration.cs](../src/PetSpa.Api/Composition/OpenApiRegistration.cs)**: Cấu hình tài liệu OpenAPI và khai báo xác thực Bearer để thử các tuyến cần đăng nhập trên Swagger UI.
  - `AddPetSpaOpenApi`: Cấu hình tài liệu API và Swagger.
- **[RequestLogging.cs](../src/PetSpa.Api/Composition/RequestLogging.cs)**: Ghi một dòng log cho mỗi request: phương thức, đường dẫn, mã trạng thái và thời gian xử lý. Không ghi body, query string hay header để không lộ mật khẩu, token hay số điện thoại (BR-GEN-08).
  - `AddRequestLogging`: Log "Request starting/finished" có sẵn của ASP.NET Core ghi cả query string nên phải tắt. Đặt mức log ở đây vì gói publish không có appsettings.json, và App Service trên Linux đổi dấu chấm trong tên App setting thành "_".
  - `UseRequestLogging`: Ghi một dòng log cho mỗi request.

### `(gốc)`

- **[Program.cs](../src/PetSpa.Api/Program.cs)**: Điểm khởi động của ứng dụng.
  - `Build`: Đăng ký các module, middleware, tuyến API và tạo ứng dụng.

## PetSpa.SharedKernel

### `Application/Abstractions/`

- **[Result.cs](../src/PetSpa.SharedKernel/Application/Abstractions/Result.cs)**: Định nghĩa kết quả nghiệp vụ và thông tin lỗi dùng chung cho các module.
  - `Result`: Khởi tạo kết quả với giá trị và trạng thái xử lý.
  - `Success`: Tạo kết quả thành công kèm dữ liệu trả về.
  - `Created`: Tạo kết quả chứa dữ liệu của bản ghi vừa tạo.
  - `NoContent`: Tạo kết quả thành công với phản hồi rỗng.
  - `NotFound`: Tạo kết quả báo không tìm thấy bản ghi.
  - `TimeError`: Tạo kết quả lỗi cho khoảng thời gian không hợp lệ.
  - `ValidationFailed`: Tạo kết quả lỗi kiểm tra dữ liệu đầu vào.
  - `UnActive`: Tạo kết quả báo hồ sơ đang không hoạt động.
  - `BadRequest`: Tạo kết quả từ chối dữ liệu đầu vào.
  - `Duplicate`: Tạo kết quả báo giá trị bị trùng.
  - `Unauthorized`: Tạo kết quả yêu cầu xác thực tài khoản.
  - `Forbidden`: Tạo kết quả từ chối thao tác do thiếu quyền.
  - `Conflict`: Tạo kết quả báo xung đột dữ liệu hoặc trạng thái.
  - `Unprocessable`: Tạo kết quả dữ liệu đúng cấu trúc nhưng vi phạm quy tắc nghiệp vụ (HTTP 422).
  - `ServiceUnavailable`: Tạo kết quả báo lỗi ghi tạm thời, thao tác đã được hoàn tác.

### `Application/Authentication/`

- **[AccountPhone.cs](../src/PetSpa.SharedKernel/Application/Authentication/AccountPhone.cs)**: Định nghĩa quy tắc chuẩn hóa và kiểm tra số di động Việt Nam.
  - `Normalize`: Chuẩn hóa số điện thoại và chuyển đầu số di động Việt Nam về dạng nội địa khi phù hợp.
  - `IsVietnameseMobile`: Kiểm tra số điện thoại có khớp định dạng di động Việt Nam.
  - `LocalMobilePattern`: Cung cấp biểu thức chính quy cho số di động Việt Nam dạng nội địa.
- **[AccountProfiles.cs](../src/PetSpa.SharedKernel/Application/Authentication/AccountProfiles.cs)**: Xử lý dữ liệu hồ sơ xác thực, hợp đồng tra cứu và quy tắc quản trị tài khoản nhân viên.
  - `FindForRegistrationByPhoneAsync`: Tra hồ sơ khách hàng bằng số điện thoại đã chuẩn hóa khi đăng ký.
  - `GetCustomerForAuthAsync`: Đọc hồ sơ xác thực tương ứng với mã khách hàng.
  - `GetStaffForAuthAsync`: Đọc hồ sơ xác thực tương ứng với mã nhân viên.
  - `GetActiveAdminIdsAsync`: Lấy danh sách mã quản trị viên đang hoạt động.
  - `CanActAsync`: Kiểm tra người gọi còn quyền quản lý tài khoản nhân viên.
  - `CanDeactivateAdminAsync`: Kiểm tra có thể vô hiệu hóa quản trị viên mà vẫn giữ quyền quản trị.
  - `TryChangeForCustomerAsync`: Đổi số đăng nhập của tài khoản gắn với khách hàng, nếu có tài khoản.
  - `TryChangeForStaffAsync`: Đổi số đăng nhập của tài khoản gắn với nhân viên, nếu có tài khoản.
  - `CanManageRole`: Kiểm tra vai trò người quản lý có được thao tác trên vai trò đích.
- **[AccountRoles.cs](../src/PetSpa.SharedKernel/Application/Authentication/AccountRoles.cs)**: Định nghĩa các vai trò được sử dụng để phân quyền tài khoản.
- **[AccountTypes.cs](../src/PetSpa.SharedKernel/Application/Authentication/AccountTypes.cs)**: Định nghĩa các loại tài khoản khách hàng và nhân viên.
- **[AuthClaimTypes.cs](../src/PetSpa.SharedKernel/Application/Authentication/AuthClaimTypes.cs)**: Định nghĩa tên các claim chuẩn dùng trong JWT.
- **[AuthorizationPolicies.cs](../src/PetSpa.SharedKernel/Application/Authentication/AuthorizationPolicies.cs)**: Định nghĩa tên chính sách phân quyền dùng chung, theo ma trận quyền ở mục 9 Quy tắc nghiệp vụ.
- **[ClaimsPrincipalExtensions.cs](../src/PetSpa.SharedKernel/Application/Authentication/ClaimsPrincipalExtensions.cs)**: Định nghĩa cách đọc danh tính và kiểm tra quyền từ claim của tài khoản.
  - `HasValidAccount`: Kiểm tra thông tin tài khoản hợp lệ.
  - `HasStaffRole`: Kiểm tra tài khoản nhân viên hợp lệ.
  - `HasFrontDeskRole`: Kiểm tra tài khoản thuộc vai trò lễ tân hoặc quản lý.
  - `GetCustomerId`: Lấy mã khách hàng từ tài khoản.
  - `GetStaffId`: Lấy mã nhân viên từ tài khoản.
  - `GetAccountId`: Lấy mã tài khoản đăng nhập để ghi người thực hiện; null nếu danh tính không hợp lệ.
  - `IsManager`: Kiểm tra tài khoản nhân sự có vai trò quản lý (chính sách Manager).
  - `CanManageStaff`: Kiểm tra tài khoản nhân sự có vai trò quản lý hoặc quản trị viên (chính sách ManagerOrAdmin).
  - `CanRecordStaffShift`: Kiểm tra quyền ghi nhận vào ca hoặc kết thúc ca: chỉ chính nhân viên của ca, để giờ thực tế không bị ghi hộ.
  - `CanManageOperations`: Kiểm tra quyền điều phối vận hành tại quầy (lễ tân, quản lý), cùng tập vai trò với chính sách FrontDesk.
  - `ReadAccount`: Đọc và kiểm tra các claim tài khoản.
  - `SingleValue`: Lấy giá trị claim duy nhất.

### `Application/Dtos/`

- **[LoginResponse.cs](../src/PetSpa.SharedKernel/Application/Dtos/LoginResponse.cs)**: Định nghĩa dữ liệu đăng nhập trả về cho bên gọi.

### `Domain/`

- **[BusinessTime.cs](../src/PetSpa.SharedKernel/Domain/BusinessTime.cs)**: Đổi qua lại giữa giờ UTC và giờ Việt Nam.
  - `ToLocal`: Đổi một mốc UTC sang ngày và giờ nghiệp vụ.
  - `DateOf`: Lấy ngày (giờ Việt Nam).
  - `TimeOf`: Lấy giờ (giờ Việt Nam).
  - `ToUtc`: Đổi ngày và giờ nghiệp vụ (ví dụ của ca làm) sang mốc UTC.
- **[Gender.cs](../src/PetSpa.SharedKernel/Domain/Gender.cs)**: Giới tính dùng chung cho khách hàng, thú cưng và nhân viên; lưu dạng chuỗi trong database.
- **[Species.cs](../src/PetSpa.SharedKernel/Domain/Species.cs)**: Loài thú cưng dùng chung cho hồ sơ thú cưng (Customer) và tùy chọn dịch vụ (Resource); lưu dạng chuỗi trong database.
- **[UtcTime.cs](../src/PetSpa.SharedKernel/Domain/UtcTime.cs)**: Chuẩn hóa thời điểm về UTC.
  - `Normalize`: Đưa thời điểm về UTC để so sánh và lưu thống nhất. DateTime có ba loại Kind: Utc (giữ nguyên), Local (đổi từ giờ máy sang UTC), Unspecified (không rõ múi giờ: coi như đã là UTC, chỉ gắn nhãn Utc).
  - `AtDatabasePrecision`: Làm tròn xuống micro giây vì PostgreSQL chỉ lưu tới micro giây (1 micro giây = 10 tick của .NET). Nhờ vậy giá trị trả về cho client trùng với giá trị đọc lại từ DB.
  - `Now`: Giờ UTC hiện tại, đã làm tròn theo độ chính xác của DB.

### `Http/`

- **[ApiProblems.cs](../src/PetSpa.SharedKernel/Http/ApiProblems.cs)**: Tạo phản hồi lỗi chuẩn ProblemDetails (RFC 9457) dùng chung cho mọi module.
  - `ForStatus`: Chọn mã mặc định theo mã HTTP khi nơi tạo lỗi không chỉ định.
  - `Validation`: Lỗi theo từng trường (400 mặc định, 422 khi vi phạm quy tắc nghiệp vụ).
  - `Problem`: Lỗi chỉ có một thông điệp, không gắn với trường cụ thể.
  - `NotFound`: Tạo lỗi 404.
  - `Conflict`: Tạo lỗi 409.
  - `Forbidden`: Tạo lỗi 403.
  - `Unauthorized`: Tạo lỗi 401.
  - `Unavailable`: Tạo lỗi 503.
  - `FirstMessage`: Lấy thông điệp đầu tiên để làm "detail" cho người đọc.
  - `Extensions`: Gắn thêm code và traceId vào phản hồi lỗi.
- **[CursorPaging.cs](../src/PetSpa.SharedKernel/Http/CursorPaging.cs)**: Phân trang danh sách bằng cursor mờ: client chỉ gửi lại nextCursor của trang trước, không tự tạo cursor.
  - `TryReadWindow`: Kiểm tra cursor và kích thước trang; trả lỗi theo trường "cursor" và "pageSize".
  - `ApplyWindow`: Áp dụng cửa sổ trang lên truy vấn đã sắp xếp; null nghĩa là đọc toàn bộ.
  - `ToPage`: Cắt phần tử đọc thêm và tạo cursor cho trang sau nếu còn dữ liệu.
  - `Encode`: Mã hóa vị trí trang thành cursor.
  - `TryDecode`: Giải mã cursor.
- **[ResultHttpExtensions.cs](../src/PetSpa.SharedKernel/Http/ResultHttpExtensions.cs)**: Chuyển kết quả nghiệp vụ Result<T> thành phản hồi HTTP theo một quy ước chung.
  - `ToHttpResult`: Thành công trả 200 (hoặc onSuccess), tạo mới trả 201 (hoặc onCreated); lỗi trả ProblemDetails.
  - `ToProblem`: Tạo ProblemDetails cho một kết quả lỗi, giữ nguyên mã HTTP mà các module đang dùng.
  - `FromErrors`: Chỉ có khóa "message" thì trả ProblemDetails thường; có khóa theo trường thì kèm "errors".
- **[ValidationFilter.cs](../src/PetSpa.SharedKernel/Http/ValidationFilter.cs)**: Chạy FluentValidation cho body của tuyến trước khi vào handler và trả lỗi theo định dạng ProblemDetails chung.
  - `WithValidation`: Kiểm tra tham số kiểu TRequest bằng IValidator&lt;TRequest> đã đăng ký. statusCode giữ mã HTTP hiện có của từng tuyến: 400 mặc định, 422 cho các tuyến Customer đã công bố mã này.
  - `InvokeAsync`: Chạy validator trước handler; sai thì trả lỗi ngay.

## Module Resource

### `Application/Abstractions/`

- **[ICategoryRepository.cs](../src/PetSpa.Modules/Resource/Application/Abstractions/ICategoryRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu danh mục dịch vụ mà tầng nghiệp vụ sử dụng.
- **[IServiceOptionRepository.cs](../src/PetSpa.Modules/Resource/Application/Abstractions/IServiceOptionRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu tùy chọn dịch vụ mà tầng nghiệp vụ sử dụng.
- **[IServiceRepository.cs](../src/PetSpa.Modules/Resource/Application/Abstractions/IServiceRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu dịch vụ mà tầng nghiệp vụ sử dụng.
- **[IServiceSuggestionModel.cs](../src/PetSpa.Modules/Resource/Application/Abstractions/IServiceSuggestionModel.cs)**: Khai báo cách hỏi mô hình AI để chọn tùy chọn dịch vụ phù hợp với nhu cầu của khách.

### `Application/Dtos/`

- **[CategoryDto.cs](../src/PetSpa.Modules/Resource/Application/Dtos/CategoryDto.cs)**: Định nghĩa dữ liệu danh mục dịch vụ trả về cho bên gọi.
- **[ServiceDto.cs](../src/PetSpa.Modules/Resource/Application/Dtos/ServiceDto.cs)**: Định nghĩa dữ liệu dịch vụ trả về cho bên gọi.
- **[ServiceOptionDto.cs](../src/PetSpa.Modules/Resource/Application/Dtos/ServiceOptionDto.cs)**: Định nghĩa dữ liệu tùy chọn dịch vụ trả về cho bên gọi.
- **[ServiceSuggestionDto.cs](../src/PetSpa.Modules/Resource/Application/Dtos/ServiceSuggestionDto.cs)**: Định nghĩa dữ liệu một tùy chọn dịch vụ được gợi ý kèm lý do.

### `Application/Services/`

- **[CategoryService.cs](../src/PetSpa.Modules/Resource/Application/Services/CategoryService.cs)**: Xử lý tra cứu, tạo, sửa và ngừng sử dụng danh mục dịch vụ.
  - `ToDto`: Chuyển dữ liệu danh mục dịch vụ sang DTO cho tầng gọi.
  - `ListAsync`: Đọc danh sách danh mục dịch vụ.
  - `GetByIdAsync`: Đọc danh mục dịch vụ theo mã và trả kết quả tìm thấy.
  - `CreateAsync`: Tạo và lưu danh mục dịch vụ.
  - `UpdateAsync`: Cập nhật các trường được gửi cho danh mục dịch vụ; trường không gửi giữ nguyên giá trị.
  - `DeleteAsync`: Yêu cầu chuyển sang không hoạt động cho danh mục dịch vụ.
- **[ServiceCatalogService.cs](../src/PetSpa.Modules/Resource/Application/Services/ServiceCatalogService.cs)**: Xử lý quản lý các dịch vụ trong từng danh mục.
  - `ToDto`: Chuyển dữ liệu dịch vụ trong danh mục sang DTO cho tầng gọi.
  - `ListAsync`: Đọc danh sách dịch vụ trong danh mục.
  - `GetByIdAsync`: Đọc dịch vụ trong danh mục theo mã và trả kết quả tìm thấy.
  - `CreateAsync`: Tạo và lưu dịch vụ trong danh mục ở đường dẫn.
  - `UpdateAsync`: Cập nhật các trường được gửi cho dịch vụ; trường không gửi giữ nguyên giá trị.
  - `DeleteAsync`: Yêu cầu chuyển sang không hoạt động cho dịch vụ trong danh mục.
- **[ServiceOptionService.cs](../src/PetSpa.Modules/Resource/Application/Services/ServiceOptionService.cs)**: Xử lý quản lý giá, thời lượng và điều kiện áp dụng của tùy chọn dịch vụ.
  - `ToDto`: Chuyển dữ liệu tùy chọn dịch vụ sang DTO cho tầng gọi.
  - `ListAsync`: Đọc danh sách tùy chọn dịch vụ.
  - `GetByIdAsync`: Đọc tùy chọn thuộc dịch vụ ở đường dẫn.
  - `CreateAsync`: Tạo và lưu tùy chọn cho dịch vụ ở đường dẫn.
  - `UpdateAsync`: Cập nhật các trường được gửi cho tùy chọn; trường không gửi giữ nguyên giá trị.
  - `DeleteAsync`: Chuyển tùy chọn thuộc dịch vụ ở đường dẫn sang không hoạt động.
  - `FindAsync`: Tìm tùy chọn theo mã; tùy chọn của dịch vụ khác được coi như không tồn tại dưới đường dẫn này.
- **[ServiceSuggestionService.cs](../src/PetSpa.Modules/Resource/Application/Services/ServiceSuggestionService.cs)**: Xử lý gợi ý dịch vụ theo mô tả nhu cầu của khách bằng mô hình AI (D-27).
  - `SuggestAsync`: Gợi ý các tùy chọn đang bán, khớp loài và cân nặng của thú cưng.

### `Application/Validators/`

- **[ResourceRequestValidators.cs](../src/PetSpa.Modules/Resource/Application/Validators/ResourceRequestValidators.cs)**: Khai báo quy tắc kiểm tra dữ liệu gửi lên khi tạo hoặc sửa danh mục, dịch vụ và tùy chọn dịch vụ.
  - `Name`: Tên bắt buộc, không vượt độ dài sau khi bỏ khoảng trắng hai đầu.
  - `ResourceStatusValue`: Trạng thái chỉ nhận các giá trị đã khai báo.
  - `ParentId`: Mã cấp cha phải dương; việc tồn tại được service kiểm tra.
  - `IsValidWeight`: Cân nặng không bắt buộc; nếu có thì nằm trong numeric(6,2) và không âm.
  - `HasTwoDecimals`: Số có tối đa hai chữ số thập phân, khớp numeric(…, 2) trong database.
  - `IsWeightRange`: Cận trên không nhỏ hơn cận dưới khi cả hai đều có.
  - `IsValidPrice`: Đơn giá không âm, vừa numeric(18,2).
  - `CreateCategoryRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.
  - `UpdateCategoryRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.
  - `CreateServiceRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.
  - `UpdateServiceRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.
  - `CreateServiceOptionRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.
  - `SuggestServicesRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.
  - `UpdateServiceOptionRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.

### `Contracts/`

- **[IResourceModule.cs](../src/PetSpa.Modules/Resource/Contracts/IResourceModule.cs)**: Khai báo truy vấn tùy chọn có thể đặt và mô tả dùng cho lịch hẹn đã tạo.
  - `GetActiveServiceOptionsAsync`: Chỉ cho phép đặt tùy chọn khi tùy chọn, dịch vụ và danh mục đều hoạt động.
  - `GetServiceOptionDescriptionsAsync`: Đọc cả tùy chọn đã ngừng hoạt động để hiển thị lịch hẹn cũ.

### `Domain/Entities/`

- **[Category.cs](../src/PetSpa.Modules/Resource/Domain/Entities/Category.cs)**: Định nghĩa danh mục dịch vụ.
- **[Service.cs](../src/PetSpa.Modules/Resource/Domain/Entities/Service.cs)**: Xử lý dịch vụ.
- **[ServiceOption.cs](../src/PetSpa.Modules/Resource/Domain/Entities/ServiceOption.cs)**: Lưu tùy chọn của dịch vụ theo loài, cân nặng, thời lượng và đơn giá.

### `Domain/Enums/`

- **[ResourceStatus.cs](../src/PetSpa.Modules/Resource/Domain/Enums/ResourceStatus.cs)**: Khai báo các trạng thái được lưu cho danh mục dịch vụ.

### `Endpoints/`

- **[CategoryEndpoints.cs](../src/PetSpa.Modules/Resource/Endpoints/CategoryEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho danh mục dịch vụ.
  - `MapCategoryEndpoints`: Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho danh mục dịch vụ.
  - `ListAsync`: Đọc danh sách danh mục dịch vụ.
  - `GetByIdAsync`: Đọc danh mục dịch vụ theo mã và trả kết quả tìm thấy.
  - `CreateAsync`: Chuyển yêu cầu HTTP đến nghiệp vụ tạo danh mục dịch vụ.
  - `UpdateAsync`: Chuyển yêu cầu cập nhật một phần danh mục dịch vụ đến nghiệp vụ.
  - `DeleteAsync`: Yêu cầu chuyển sang không hoạt động cho danh mục dịch vụ.
  - `ToResponse`: Chuyển dữ liệu danh mục dịch vụ sang cấu trúc phản hồi HTTP.

### `Endpoints/Requests/`

- **[CreateCategoryRequest.cs](../src/PetSpa.Modules/Resource/Endpoints/Requests/CreateCategoryRequest.cs)**: Định nghĩa dữ liệu gửi lên khi tạo danh mục dịch vụ.
- **[CreateServiceOptionRequest.cs](../src/PetSpa.Modules/Resource/Endpoints/Requests/CreateServiceOptionRequest.cs)**: Định nghĩa dữ liệu gửi lên khi tạo tùy chọn dịch vụ; mã dịch vụ lấy từ đường dẫn.
- **[CreateServiceRequest.cs](../src/PetSpa.Modules/Resource/Endpoints/Requests/CreateServiceRequest.cs)**: Định nghĩa dữ liệu gửi lên khi tạo dịch vụ trong danh mục; mã danh mục lấy từ đường dẫn.
- **[SuggestServicesRequest.cs](../src/PetSpa.Modules/Resource/Endpoints/Requests/SuggestServicesRequest.cs)**: Định nghĩa dữ liệu khách gửi lên để được gợi ý dịch vụ.
- **[UpdateCategoryRequest.cs](../src/PetSpa.Modules/Resource/Endpoints/Requests/UpdateCategoryRequest.cs)**: Định nghĩa dữ liệu gửi lên khi cập nhật một phần danh mục dịch vụ; trường không gửi giữ nguyên giá trị.
- **[UpdateServiceOptionRequest.cs](../src/PetSpa.Modules/Resource/Endpoints/Requests/UpdateServiceOptionRequest.cs)**: Định nghĩa dữ liệu gửi lên khi cập nhật một phần tùy chọn dịch vụ; trường không gửi giữ nguyên giá trị.
- **[UpdateServiceRequest.cs](../src/PetSpa.Modules/Resource/Endpoints/Requests/UpdateServiceRequest.cs)**: Định nghĩa dữ liệu gửi lên khi cập nhật một phần dịch vụ; trường không gửi giữ nguyên giá trị.

### `Endpoints/`

- **[ResourceEndpointResults.cs](../src/PetSpa.Modules/Resource/Endpoints/ResourceEndpointResults.cs)**: Gắn chính sách quản lý danh mục và mã lỗi quyền cho các tuyến ghi của Resource.
  - `RequireResourceManager`: Gắn chính sách yêu cầu quyền quản lý danh mục vào tuyến.

### `Endpoints/Responses/`

- **[CategoryResponse.cs](../src/PetSpa.Modules/Resource/Endpoints/Responses/CategoryResponse.cs)**: Định nghĩa dữ liệu danh mục dịch vụ trả về cho bên gọi.
- **[ServiceOptionResponse.cs](../src/PetSpa.Modules/Resource/Endpoints/Responses/ServiceOptionResponse.cs)**: Định nghĩa dữ liệu tùy chọn dịch vụ trả về cho bên gọi.
- **[ServiceResponse.cs](../src/PetSpa.Modules/Resource/Endpoints/Responses/ServiceResponse.cs)**: Định nghĩa dữ liệu dịch vụ trả về cho bên gọi.
- **[ServiceSuggestionResponse.cs](../src/PetSpa.Modules/Resource/Endpoints/Responses/ServiceSuggestionResponse.cs)**: Định nghĩa danh sách tùy chọn dịch vụ được gợi ý trả về cho client.

### `Endpoints/`

- **[ServiceEndpoints.cs](../src/PetSpa.Modules/Resource/Endpoints/ServiceEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho dịch vụ.
  - `MapServiceEndpoints`: Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho dịch vụ.
  - `ListByCategoryAsync`: Liệt kê dịch vụ của danh mục ở đường dẫn.
  - `SearchAsync`: Tìm dịch vụ theo danh mục và từ khóa.
  - `GetByIdAsync`: Đọc dịch vụ theo mã và trả kết quả tìm thấy.
  - `CreateAsync`: Tạo dịch vụ trong danh mục ở đường dẫn.
  - `UpdateAsync`: Cập nhật một phần dịch vụ.
  - `DeleteAsync`: Yêu cầu chuyển sang không hoạt động cho dịch vụ.
  - `ToResponse`: Chuyển dữ liệu dịch vụ sang cấu trúc phản hồi HTTP.
- **[ServiceOptionEndpoints.cs](../src/PetSpa.Modules/Resource/Endpoints/ServiceOptionEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho tùy chọn dịch vụ, lồng dưới dịch vụ.
  - `MapServiceOptionEndpoints`: Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho tùy chọn dịch vụ.
  - `ListAsync`: Lấy tùy chọn của dịch vụ, lọc theo trạng thái, loài và cân nặng.
  - `GetByIdAsync`: Đọc một tùy chọn của dịch vụ.
  - `CreateAsync`: Tạo tùy chọn cho dịch vụ ở đường dẫn.
  - `UpdateAsync`: Cập nhật một phần tùy chọn của dịch vụ.
  - `DeleteAsync`: Chuyển tùy chọn sang không hoạt động.
  - `ToResponse`: Chuyển dữ liệu tùy chọn dịch vụ sang cấu trúc phản hồi HTTP.
- **[ServiceSuggestionEndpoints.cs](../src/PetSpa.Modules/Resource/Endpoints/ServiceSuggestionEndpoints.cs)**: Đăng ký tuyến gợi ý dịch vụ theo nhu cầu, chỉ dành cho khách hàng đã đăng nhập (D-27).
  - `MapServiceSuggestionEndpoints`: Gắn tuyến gợi ý dịch vụ và khai báo quyền truy cập.
  - `SuggestAsync`: Gợi ý dịch vụ theo mô tả, loài và cân nặng.
  - `ToResponse`: Chuyển gợi ý sang cấu trúc phản hồi HTTP.

### `Infrastructure/Configuration/`

- **[GeminiOptions.cs](../src/PetSpa.Modules/Resource/Infrastructure/Configuration/GeminiOptions.cs)**: Định nghĩa cấu hình gọi Gemini API. Khóa để trống thì chỉ tính năng gợi ý dịch vụ không khả dụng.

### `Infrastructure/Persistence/Configurations/`

- **[CategoryConfiguration.cs](../src/PetSpa.Modules/Resource/Infrastructure/Persistence/Configurations/CategoryConfiguration.cs)**: Ánh xạ danh mục dịch vụ sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho danh mục dịch vụ.
- **[ServiceConfiguration.cs](../src/PetSpa.Modules/Resource/Infrastructure/Persistence/Configurations/ServiceConfiguration.cs)**: Ánh xạ dịch vụ sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho dịch vụ.
- **[ServiceOptionConfiguration.cs](../src/PetSpa.Modules/Resource/Infrastructure/Persistence/Configurations/ServiceOptionConfiguration.cs)**: Ánh xạ tùy chọn dịch vụ sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho tùy chọn dịch vụ.

### `Infrastructure/Persistence/Repositories/`

- **[CategoryRepository.cs](../src/PetSpa.Modules/Resource/Infrastructure/Persistence/Repositories/CategoryRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu danh mục dịch vụ qua EF Core.
  - `ListAsync`: Đọc danh sách danh mục dịch vụ.
  - `GetByIdAsync`: Đọc danh mục dịch vụ theo mã và trả kết quả tìm thấy.
  - `NameExistsAsync`: Kiểm tra tên đã tồn tại.
  - `Add`: Đưa bản ghi mới vào danh sách chờ lưu.
  - `TrySaveChangesAsync`: Thử lưu thay đổi vào cơ sở dữ liệu.
- **[ServiceOptionRepository.cs](../src/PetSpa.Modules/Resource/Infrastructure/Persistence/Repositories/ServiceOptionRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu tùy chọn dịch vụ qua EF Core.
  - `ListAsync`: Đọc danh sách tùy chọn dịch vụ.
  - `ListBookableAsync`: Đọc mọi tùy chọn đặt được cho loài và cân nặng, kèm dịch vụ của từng tùy chọn.
  - `FitWeight`: Giữ các tùy chọn có khoảng cân nặng chứa cân nặng của thú cưng; chưa biết cân nặng thì không lọc.
  - `GetByIdAsync`: Đọc tùy chọn dịch vụ theo mã và trả kết quả tìm thấy.
  - `Add`: Đưa bản ghi mới vào danh sách chờ lưu.
  - `SaveChangesAsync`: Lưu thay đổi vào cơ sở dữ liệu.
- **[ServiceRepository.cs](../src/PetSpa.Modules/Resource/Infrastructure/Persistence/Repositories/ServiceRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu dịch vụ qua EF Core.
  - `ListAsync`: Đọc danh sách dịch vụ.
  - `GetByIdAsync`: Đọc dịch vụ theo mã và trả kết quả tìm thấy.
  - `NameExistsAsync`: Kiểm tra tên đã tồn tại.
  - `Add`: Đưa bản ghi mới vào danh sách chờ lưu.
  - `TrySaveChangesAsync`: Thử lưu thay đổi vào cơ sở dữ liệu.
  - `SaveChangesAsync`: Lưu thay đổi vào cơ sở dữ liệu.

### `Infrastructure/Persistence/`

- **[ResourceDbContext.cs](../src/PetSpa.Modules/Resource/Infrastructure/Persistence/ResourceDbContext.cs)**: Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module danh mục dịch vụ.
  - `ResourceDbContext`: Khởi tạo DbContext với cấu hình được cung cấp.
  - `OnModelCreating`: Chọn schema resource và nạp cấu hình ánh xạ các bảng danh mục.

### `Infrastructure/Services/`

- **[GeminiSuggestionModel.cs](../src/PetSpa.Modules/Resource/Infrastructure/Services/GeminiSuggestionModel.cs)**: Gọi Gemini Interactions API để chọn dịch vụ phù hợp trong danh sách ứng viên.
  - `SuggestAsync`: Hỏi mô hình một lần, không tự thử lại; mọi lỗi phía Gemini đều trả null.
  - `CreateBody`: Tạo nội dung yêu cầu; store = false để Google không lưu lượt hỏi cho việc tra lại.
  - `ReadSuggestions`: Ghép phần văn bản của bước model_output rồi đọc JSON bên trong; bỏ qua các bước khác như suy luận.
- **[ResourceModuleContract.cs](../src/PetSpa.Modules/Resource/Infrastructure/Services/ResourceModuleContract.cs)**: Xử lý tra tùy chọn có thể đặt và mô tả dịch vụ cho các module khác.
  - `GetActiveServiceOptionsAsync`: Lấy các tùy chọn dịch vụ đang hoạt động.
  - `GetServiceOptionDescriptionsAsync`: Đọc mô tả tùy chọn đã được tham chiếu, kể cả tùy chọn ngừng hoạt động.

### `(gốc)`

- **[ResourceModule.cs](../src/PetSpa.Modules/Resource/ResourceModule.cs)**: Đăng ký cơ sở dữ liệu và các thành phần của module danh mục dịch vụ.
  - `AddResourceModule`: Đăng ký các dịch vụ của module danh mục dịch vụ.
  - `AddServiceSuggestions`: Đăng ký gợi ý dịch vụ bằng Gemini (D-27). Thiếu khóa API thì ứng dụng vẫn khởi động, chỉ tuyến gợi ý trả 503.
  - `MapResourceModuleEndpoint`: Đăng ký các endpoint của module danh mục dịch vụ.

## Module Customer

### `Application/Abstractions/`

- **[ICustomerRepository.cs](../src/PetSpa.Modules/Customer/Application/Abstractions/ICustomerRepository.cs)**: Khai báo các thao tác đọc và ghi hồ sơ khách hàng mà tầng nghiệp vụ sử dụng.
- **[ICustomerService.cs](../src/PetSpa.Modules/Customer/Application/Abstractions/ICustomerService.cs)**: Khai báo các thao tác đọc và xử lý hồ sơ khách hàng cho tầng gọi.
- **[IPetRepository.cs](../src/PetSpa.Modules/Customer/Application/Abstractions/IPetRepository.cs)**: Khai báo các thao tác đọc và ghi hồ sơ thú cưng mà tầng nghiệp vụ sử dụng.
- **[IPetService.cs](../src/PetSpa.Modules/Customer/Application/Abstractions/IPetService.cs)**: Khai báo các thao tác đọc và xử lý hồ sơ thú cưng cho tầng gọi.

### `Application/`

- **[CustomerContact.cs](../src/PetSpa.Modules/Customer/Application/CustomerContact.cs)**: Định nghĩa thông tin liên hệ khách hàng.
  - `NormalizePhone`: Chuẩn hóa số điện thoại khách hàng theo cùng quy tắc với tài khoản.
  - `NormalizeEmail`: Loại khoảng trắng ngoài và chuyển email về chữ thường, trả null khi bỏ trống.
  - `PhoneSearchDigits`: Đổi từ khóa chỉ gồm chữ số và dấu ngăn cách thành dãy số để tìm, +84 thành 0; trả null nếu không phải số điện thoại.
  - `IsValidPhone`: Kiểm tra số di động Việt Nam sau khi chuẩn hóa.

### `Application/Services/`

- **[CustomerService.cs](../src/PetSpa.Modules/Customer/Application/Services/CustomerService.cs)**: Xử lý tra cứu và cập nhật hồ sơ khách hàng.
  - `GetAsync`: Đọc khách hàng ACTIVE; keyword khớp một phần họ tên (không phân biệt hoa thường) hoặc một phần số điện thoại.
  - `GetByIdAsync`: Đọc khách hàng theo mã và trả kết quả tìm thấy.
  - `CreateAsync`: Lưu hồ sơ khách hàng mới. Dữ liệu đã được kiểm tra ở endpoint bằng validator của request.
  - `UpdateAsync`: Cập nhật các trường được gửi và làm mới dấu quyền nếu trạng thái đổi.
  - `SaveAsync`: Lưu hồ sơ, ánh xạ phản hồi và xử lý lỗi trùng thông tin liên hệ.
- **[PetService.cs](../src/PetSpa.Modules/Customer/Application/Services/PetService.cs)**: Xử lý tra cứu và cập nhật hồ sơ thú cưng.
  - `GetByIdAsync`: Đọc hồ sơ thú cưng theo mã và trả phản hồi tương ứng.
  - `GetAllByIdAsync`: Đọc danh sách thú cưng theo mã khách hàng và phân biệt hồ sơ khách hàng không tồn tại.
  - `CreateAsync`: Tạo hồ sơ thú cưng cho chủ nuôi đang hoạt động.
  - `UpdateAsync`: Cập nhật các trường được gửi của hồ sơ thú cưng.

### `Application/Validators/`

- **[CreateCustomerRequestValidator.cs](../src/PetSpa.Modules/Customer/Application/Validators/CreateCustomerRequestValidator.cs)**: Khai báo quy tắc kiểm tra dữ liệu khi tạo hồ sơ khách hàng.
  - `CreateCustomerRequestValidator`: Đăng ký các quy tắc kiểm tra từng trường của yêu cầu.
- **[CreatePetRequestValidator.cs](../src/PetSpa.Modules/Customer/Application/Validators/CreatePetRequestValidator.cs)**: Khai báo quy tắc kiểm tra dữ liệu khi tạo hồ sơ thú cưng.
  - `CreatePetRequestValidator`: Đăng ký các quy tắc kiểm tra từng trường của yêu cầu.
- **[UpdateCustomerRequestValidator.cs](../src/PetSpa.Modules/Customer/Application/Validators/UpdateCustomerRequestValidator.cs)**: Khai báo quy tắc kiểm tra dữ liệu khi cập nhật hồ sơ khách hàng.
  - `UpdateCustomerRequestValidator`: Đăng ký các quy tắc kiểm tra từng trường của yêu cầu.
  - `HasChanges`: Kiểm tra yêu cầu cập nhật có gửi ít nhất một trường cần sửa.
- **[UpdatePetRequestValidator.cs](../src/PetSpa.Modules/Customer/Application/Validators/UpdatePetRequestValidator.cs)**: Khai báo quy tắc kiểm tra dữ liệu khi cập nhật hồ sơ thú cưng.
  - `UpdatePetRequestValidator`: Đăng ký các quy tắc kiểm tra từng trường của yêu cầu.
  - `HasChanges`: Kiểm tra yêu cầu cập nhật có gửi ít nhất một trường cần sửa.

### `Contracts/Dtos/`

- **[BookingContactDto.cs](../src/PetSpa.Modules/Customer/Contracts/Dtos/BookingContactDto.cs)**: Định nghĩa dữ liệu thông tin liên hệ lưu trên lịch hẹn trả về cho bên gọi.
- **[BookingCustomerDto.cs](../src/PetSpa.Modules/Customer/Contracts/Dtos/BookingCustomerDto.cs)**: Định nghĩa dữ liệu hồ sơ khách hàng và thú cưng dùng để đặt lịch trả về cho bên gọi.
- **[PetCareInfoDto.cs](../src/PetSpa.Modules/Customer/Contracts/Dtos/PetCareInfoDto.cs)**: Định nghĩa thông tin chăm sóc thú cưng trả về cho module khác để nhân viên thực hiện dịch vụ đọc.

### `Contracts/`

- **[ICustomerModule.cs](../src/PetSpa.Modules/Customer/Contracts/ICustomerModule.cs)**: Khai báo cách xác minh thú cưng và đọc thông tin liên hệ khi đặt lịch.
  - `GetBookingCustomerAsync`: Lấy thông tin chủ nuôi và thú cưng đang hoạt động để tạo lịch hẹn.
  - `GetBookingContactAsync`: Lấy tên và số điện thoại của khách hàng đang hoạt động để điền liên hệ lịch hẹn.
  - `GetPetCareInfosAsync`: Lấy tên, loài, cân nặng và ghi chú đặc biệt của thú cưng, kể cả thú cưng đã ngừng hoạt động (lịch cũ vẫn cần hiển thị).

### `(gốc)`

- **[CustomerModule.cs](../src/PetSpa.Modules/Customer/CustomerModule.cs)**: Đăng ký cơ sở dữ liệu và các thành phần của module khách hàng và thú cưng.
  - `AddCustomerModule`: Đăng ký các dịch vụ của module khách hàng.
  - `MapCustomerModuleEndpoint`: Đăng ký các endpoint của module khách hàng.

### `Domain/Entities/`

- **[Customer.cs](../src/PetSpa.Modules/Customer/Domain/Entities/Customer.cs)**: Lưu hồ sơ liên hệ, trạng thái và các thú cưng của khách hàng.
- **[Pet.cs](../src/PetSpa.Modules/Customer/Domain/Entities/Pet.cs)**: Lưu hồ sơ thú cưng, chủ nuôi, đặc điểm và ghi chú chăm sóc.

### `Domain/Enums/`

- **[CustomerStatus.cs](../src/PetSpa.Modules/Customer/Domain/Enums/CustomerStatus.cs)**: Khai báo các trạng thái được lưu cho khách hàng.
- **[PetStatus.cs](../src/PetSpa.Modules/Customer/Domain/Enums/PetStatus.cs)**: Khai báo các trạng thái được lưu cho thú cưng.

### `Endpoints/`

- **[CustomerEndpoints.cs](../src/PetSpa.Modules/Customer/Endpoints/CustomerEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho khách hàng.
  - `MapCustomerEndpoint`: Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho khách hàng.
  - `GetCustomersAsync`: Đọc danh sách hồ sơ khách hàng và chuyển kết quả sang phản hồi HTTP.
  - `GetCustomerByIdAsync`: Kiểm tra quyền quản lý hoặc quyền xem hồ sơ của chính mình trước khi đọc khách hàng.
  - `CreateCustomerAsync`: Tạo khách hàng mới.
  - `UpdateCustomerAsync`: Kiểm tra quyền quản lý hoặc quyền tự sửa trường được phép rồi cập nhật hồ sơ.
- **[PetEndpoints.cs](../src/PetSpa.Modules/Customer/Endpoints/PetEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho thú cưng.
  - `MapPetEndpoint`: Đăng ký các tuyến hồ sơ và ghi chú thú cưng theo quyền truy cập.
  - `GetPetByIdAsync`: Đọc thú cưng và kiểm tra người gọi có quyền quản lý hoặc là chủ nuôi.
  - `GetAllPetsAsync`: Kiểm tra quyền và trả danh sách thú cưng của khách hàng.
  - `CreatePetAsync`: Tạo thú cưng cho khách hàng ở đường dẫn.
  - `UpdatePetAsync`: Chuyển yêu cầu cập nhật thú cưng sang nghiệp vụ và trả kết quả HTTP.

### `Endpoints/Requests/`

- **[CreateCustomerRequest.cs](../src/PetSpa.Modules/Customer/Endpoints/Requests/CreateCustomerRequest.cs)**: Định nghĩa dữ liệu gửi lên khi tạo khách hàng.
- **[CreatePetRequest.cs](../src/PetSpa.Modules/Customer/Endpoints/Requests/CreatePetRequest.cs)**: Định nghĩa dữ liệu gửi lên khi tạo thú cưng; mã khách hàng lấy từ đường dẫn.
- **[UpdateCustomerRequest.cs](../src/PetSpa.Modules/Customer/Endpoints/Requests/UpdateCustomerRequest.cs)**: Định nghĩa dữ liệu gửi lên khi cập nhật một phần khách hàng; trường không gửi giữ nguyên giá trị.
- **[UpdatePetRequest.cs](../src/PetSpa.Modules/Customer/Endpoints/Requests/UpdatePetRequest.cs)**: Định nghĩa dữ liệu gửi lên khi cập nhật một phần thú cưng, gồm cả ghi chú đặc biệt; trường không gửi giữ nguyên giá trị.

### `Endpoints/Responses/`

- **[CustomerResponse.cs](../src/PetSpa.Modules/Customer/Endpoints/Responses/CustomerResponse.cs)**: Định nghĩa dữ liệu khách hàng trả về cho bên gọi.
- **[PetResponse.cs](../src/PetSpa.Modules/Customer/Endpoints/Responses/PetResponse.cs)**: Định nghĩa dữ liệu thú cưng trả về cho bên gọi.

### `Infrastructure/Persistence/Configurations/`

- **[CustomerConfiguration.cs](../src/PetSpa.Modules/Customer/Infrastructure/Persistence/Configurations/CustomerConfiguration.cs)**: Ánh xạ khách hàng sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho khách hàng.
- **[PetConfiguration.cs](../src/PetSpa.Modules/Customer/Infrastructure/Persistence/Configurations/PetConfiguration.cs)**: Ánh xạ thú cưng sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho thú cưng.

### `Infrastructure/Persistence/`

- **[CustomerDbContext.cs](../src/PetSpa.Modules/Customer/Infrastructure/Persistence/CustomerDbContext.cs)**: Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module khách hàng và thú cưng.
  - `CustomerDbContext`: Khởi tạo DbContext với cấu hình được cung cấp.
  - `OnModelCreating`: Cấu hình mô hình dữ liệu của DbContext.

### `Infrastructure/Persistence/Repositories/`

- **[CustomerRepository.cs](../src/PetSpa.Modules/Customer/Infrastructure/Persistence/Repositories/CustomerRepository.cs)**: Triển khai các thao tác đọc và ghi hồ sơ khách hàng qua EF Core.
  - `BeginWriteAsync`: Mở giao dịch ghi cho hồ sơ khách hàng.
  - `GetPageAsync`: Đọc một trang khách ACTIVE theo mã tăng dần; đọc thêm một người để biết còn trang sau.
  - `GetByIdAsync`: Đọc khách hàng theo mã.
  - `GetTrackedAsync`: Tải khách hàng kèm thú cưng (có theo dõi thay đổi) để cập nhật.
  - `Add`: Đánh dấu hồ sơ mới để thêm khi lưu.
  - `SaveAsync`: Lưu hồ sơ và báo lỗi trùng thông tin liên hệ.
  - `FindDuplicate`: Cho biết trường bị trùng khi lỗi lưu là vi phạm chỉ mục unique của số điện thoại hoặc email; lỗi khác trả null.
  - `EscapeLikePattern`: Trong mẫu LIKE, '%' và '_' là ký tự đại diện. Thêm '\' trước chúng (và trước chính '\') để khách gõ "50%" thì tìm đúng chuỗi "50%" chứ không phải "50 + bất kỳ".
- **[PetRepository.cs](../src/PetSpa.Modules/Customer/Infrastructure/Persistence/Repositories/PetRepository.cs)**: Triển khai các thao tác đọc và ghi hồ sơ thú cưng qua EF Core.
  - `GetByIdAsync`: Đọc thú cưng theo mã, không theo dõi thay đổi.
  - `GetByCustomerAsync`: Đọc thú cưng của khách theo mã tăng dần; trả null nếu không có khách.
  - `GetCustomerStatusAsync`: Đọc trạng thái chủ nuôi; trả null nếu không có khách.
  - `GetTrackedAsync`: Tải thú cưng (có theo dõi thay đổi) để cập nhật.
  - `Add`: Đánh dấu hồ sơ mới để thêm khi lưu.
  - `SaveChangesAsync`: Lưu các thay đổi đang theo dõi.

### `Infrastructure/Services/`

- **[CustomerAuthProfiles.cs](../src/PetSpa.Modules/Customer/Infrastructure/Services/CustomerAuthProfiles.cs)**: Xử lý truy vấn hồ sơ khách hàng để đăng ký và xác thực tài khoản.
  - `FindForRegistrationByPhoneAsync`: Tra hồ sơ khách hàng bằng số điện thoại đã chuẩn hóa khi đăng ký.
  - `GetCustomerForAuthAsync`: Đọc hồ sơ xác thực tương ứng với mã khách hàng.
  - `Profiles`: Tạo truy vấn chỉ đọc để ánh xạ hồ sơ khách hàng sang hồ sơ xác thực.
  - `AccountProfile`: Cấu trúc hồ sơ trả cho Auth.
- **[CustomerModuleContract.cs](../src/PetSpa.Modules/Customer/Infrastructure/Services/CustomerModuleContract.cs)**: Xử lý thao tác xác minh chủ nuôi và tra thông tin khách hàng để đặt lịch.
  - `GetBookingCustomerAsync`: Lấy thông tin chủ nuôi và thú cưng đang hoạt động để tạo lịch hẹn.
  - `GetBookingContactAsync`: Lấy tên và số điện thoại của khách hàng đang hoạt động để điền liên hệ lịch hẹn.
  - `GetPetCareInfosAsync`: Lấy thông tin chăm sóc của các thú cưng, không lọc theo trạng thái.
  - `FindActivePair`: Tạo truy vấn xác minh thú cưng thuộc đúng khách hàng và cả hai còn hoạt động.

## Module Booking

### `Application/Abstractions/`

- **[IBookingRepository.cs](../src/PetSpa.Modules/Booking/Application/Abstractions/IBookingRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu lịch hẹn mà tầng nghiệp vụ sử dụng.

### `Application/Dtos/`

- **[BookingCommands.cs](../src/PetSpa.Modules/Booking/Application/Dtos/BookingCommands.cs)**: Định nghĩa dữ liệu yêu cầu tạo, cập nhật một phần và chuyển trạng thái lịch hẹn.
  - `ParseStatus`: Đổi tên trạng thái HTTP sang trạng thái nghiệp vụ; null khi giá trị không được phép.
- **[BookingDto.cs](../src/PetSpa.Modules/Booking/Application/Dtos/BookingDto.cs)**: Định nghĩa dữ liệu lịch hẹn, chi tiết, phân trang và người thao tác.
  - `CanAccess`: Kiểm tra người gọi thuộc nhóm lễ tân hoặc quản lý, hoặc là khách sở hữu lịch.

### `Application/Services/`

- **[BookingService.cs](../src/PetSpa.Modules/Booking/Application/Services/BookingService.cs)**: Xử lý tra cứu, tạo, cập nhật và chuyển trạng thái lịch hẹn.
  - `GetByIdAsync`: Đọc lịch hẹn theo mã và kiểm tra người gọi có quyền xem lịch.
  - `GetPageAsync`: Lọc và phân trang lịch hẹn cho nhóm lễ tân và quản lý.
  - `CreateAsync`: Tạo lịch hẹn kèm thông tin liên hệ và giá của các tùy chọn tại thời điểm đặt.
  - `UpdateAsync`: PATCH: cập nhật thông tin lịch, thay dịch vụ và chuyển trạng thái trong cùng một giao dịch. Mỗi phần chỉ chạy khi body có trường tương ứng; một phần thất bại thì không lưu phần nào.
  - `ApplyDetailsAsync`: Sửa giờ hẹn, liên hệ và ghi chú; chỉ cho lịch PENDING. Trả null khi thành công, trả lỗi khi thất bại.
  - `ApplyServicesAsync`: Thay tập tùy chọn trước bàn giao; giữ giá của các dòng còn lại, dòng mới lấy giá hiện hành. D-24: sau check-in (CONFIRMED) chỉ được thêm dịch vụ, không được bỏ dịch vụ đã nhận.
  - `ApplyStatusAsync`: Tiếp nhận (PENDING -> CONFIRMED) hoặc chốt lịch (CONFIRMED -> COMPLETED) khi đủ điều kiện.
  - `CancelAsync`: Hủy lịch hẹn và các dòng dịch vụ. D-24: chỉ lịch PENDING (chưa check-in) được hủy.
  - `UpdateInTransactionAsync`: Kiểm tra quyền, mở giao dịch, đọc lịch hẹn rồi gọi hàm `update` để sửa lịch đó.
  - `SaveAsync`: Cập nhật thời điểm sửa, lưu lịch hẹn và trả DTO.
  - `GetOptionsAsync`: Tra tùy chọn đang hoạt động (kết quả là từ điển theo mã) và ghi lỗi cho các mã không dùng được.
  - `ValidateUtc`: Ghi lỗi khi thời điểm hẹn thiếu, không ở UTC hoặc nằm ngoài phạm vi hỗ trợ.
  - `ValidateNotPast`: Giờ hẹn không được ở quá khứ; cho phép lệch đồng hồ nhỏ khi quầy đặt lịch cho khách đang có mặt. Bỏ qua nếu giờ hẹn đã bị báo lỗi ở ValidateUtc.
  - `ValidatePetFit`: BR-RES-05: tùy chọn phải đúng loài của thú cưng; nếu đã biết cân nặng thì phải nằm trong khoảng của tùy chọn. Thú cưng chưa có cân nặng vẫn đặt được, quầy cân và chọn lại tùy chọn khi tiếp nhận.
  - `ValidateServices`: Kiểm tra danh sách mã tùy chọn có phần tử, hợp lệ và không trùng.
  - `NormalizePhone`: Kiểm tra số liên hệ; trả null nếu không hợp lệ. Số di động Việt Nam dạng quốc tế (+843…, +845…, +847…, +848…, +849…) được đổi về dạng nội địa 0….
  - `StatusOrder`: Chuyển trạng thái lịch hẹn thành thứ tự dùng khi phân trang (giống thứ tự sắp xếp trong repository).
  - `TryReadCursor`: Giải mã cursor (chuỗi Base64Url chứa JSON) và kiểm tra các giá trị bên trong.
  - `ToDto`: Chuyển lịch hẹn cùng các chi tiết và giá đã lưu sang DTO.

### `(gốc)`

- **[BookingModule.cs](../src/PetSpa.Modules/Booking/BookingModule.cs)**: Đăng ký cơ sở dữ liệu và các thành phần của module đặt lịch.
  - `AddBookingModule`: Đăng ký các dịch vụ của module lịch hẹn.
  - `MapBookingModuleEndpoint`: Đăng ký các endpoint của module lịch hẹn.

### `Contracts/`

- **[BookingContractDtos.cs](../src/PetSpa.Modules/Booking/Contracts/BookingContractDtos.cs)**: Định nghĩa dữ liệu lịch hẹn dùng khi bàn giao phiên, đồng bộ tiến độ hoặc tính tiền.
- **[IBookingModule.cs](../src/PetSpa.Modules/Booking/Contracts/IBookingModule.cs)**: Khai báo hợp đồng bàn giao, đồng bộ tiến độ và dữ liệu tính tiền của lịch hẹn cho các module khác.
  - `GetHandoffCandidateAsync`: Chạy trong giao dịch của Operation để lịch và nhóm phiên được lưu cùng nhau. Đọc lịch và xác định các chi tiết có thể bàn giao hoặc đã bàn giao.
  - `MarkSessionsCreatedAsync`: Ghi mốc đã tạo phiên và tập chi tiết bàn giao trong giao dịch của module gọi.
  - `SyncDetailStatusAsync`: Đồng bộ tiến độ của phiên vào chi tiết lịch hẹn đã bàn giao; lịch được xác định từ chi tiết.
  - `GetSessionGroupsByDetailIdsAsync`: Ánh xạ mỗi mã dòng dịch vụ sang nhóm bàn giao của lịch chứa nó (mọi trạng thái lịch) để vận hành theo dõi. Mã dòng không tồn tại không có trong kết quả.
  - `GetDetailCareContextsAsync`: Đọc thú cưng, dịch vụ và ghi chú đặc biệt của các dòng dịch vụ; Operation chỉ trả cho người được phép xem phiên.
  - `GetBillableBookingAsync`: Đọc lịch COMPLETED và trả các chi tiết đủ điều kiện tính tiền.

### `Domain/Entities/`

- **[Booking.cs](../src/PetSpa.Modules/Booking/Domain/Entities/Booking.cs)**: Lưu lịch hẹn, thông tin liên hệ, mốc bàn giao và các chi tiết dịch vụ.
  - `HandedOffDetailIds`: Lấy mã các chi tiết đã bàn giao, tăng dần.
  - `HasCompleteHandoff`: Kiểm tra lịch đã bàn giao và mọi chi tiết chưa hủy đều nằm trong tập bàn giao.
  - `AtDatabasePrecision`: Cắt phần nhỏ hơn micro giây để khớp độ chính xác của PostgreSQL.
  - `UtcNow`: Lấy thời điểm UTC hiện tại với độ chính xác của cột thời gian.
- **[BookingDetail.cs](../src/PetSpa.Modules/Booking/Domain/Entities/BookingDetail.cs)**: Lưu tùy chọn dịch vụ, giá tại thời điểm đặt và tiến độ của từng dòng lịch hẹn.
  - `IsFinished`: Dòng đã kết thúc: hoàn thành, đã hủy hoặc dừng vì sự cố.
  - `CanSyncTo`: Tiến độ phiên chỉ đi tới: dòng chờ được bắt đầu, hoàn tất hoặc dừng vì sự cố; dòng đang làm được hoàn tất hoặc dừng. Dòng đã kết thúc không đổi nữa.

### `Domain/Enums/`

- **[BookingDetailStatus.cs](../src/PetSpa.Modules/Booking/Domain/Enums/BookingDetailStatus.cs)**: Khai báo các trạng thái được lưu cho chi tiết dịch vụ của lịch hẹn.
- **[BookingStatus.cs](../src/PetSpa.Modules/Booking/Domain/Enums/BookingStatus.cs)**: Khai báo các trạng thái được lưu cho lịch hẹn.

### `Domain/Exceptions/`

- **[BookingDetailInUseException.cs](../src/PetSpa.Modules/Booking/Domain/Exceptions/BookingDetailInUseException.cs)**: Biểu diễn lỗi khi chi tiết lịch hẹn đã được tham chiếu và không thể xóa.

### `Endpoints/`

- **[BookingEndpoints.cs](../src/PetSpa.Modules/Booking/Endpoints/BookingEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho lịch hẹn.
  - `MapBookingEndpoints`: Gắn các tuyến lịch hẹn và chính sách truy cập tương ứng.
  - `GetByIdAsync`: Đọc lịch hẹn theo mã và trả kết quả tìm thấy.
  - `GetPageAsync`: Đọc bộ lọc HTTP, chuyển trạng thái sang enum rồi yêu cầu trang lịch hẹn.
  - `CreateAsync`: Chuyển yêu cầu HTTP đến nghiệp vụ tạo lịch hẹn.
  - `UpdateAsync`: Chuyển yêu cầu cập nhật một phần lịch hẹn đến nghiệp vụ.
  - `CancelAsync`: Yêu cầu hủy lịch hẹn theo mã được gửi.
  - `Actor`: Tạo thông tin người gọi từ vai trò và mã khách hàng trong tài khoản.
  - `ToHttpResult`: Chuyển trạng thái nghiệp vụ và dữ liệu đi kèm thành phản hồi HTTP.

### `Infrastructure/Persistence/`

- **[BookingDbContext.cs](../src/PetSpa.Modules/Booking/Infrastructure/Persistence/BookingDbContext.cs)**: Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module đặt lịch.
  - `BookingDbContext`: Khởi tạo DbContext với cấu hình được cung cấp.
  - `OnModelCreating`: Cấu hình mô hình dữ liệu của DbContext.

### `Infrastructure/Persistence/Configurations/`

- **[BookingConfiguration.cs](../src/PetSpa.Modules/Booking/Infrastructure/Persistence/Configurations/BookingConfiguration.cs)**: Ánh xạ lịch hẹn sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho lịch hẹn.
- **[BookingDetailConfiguration.cs](../src/PetSpa.Modules/Booking/Infrastructure/Persistence/Configurations/BookingDetailConfiguration.cs)**: Ánh xạ chi tiết dịch vụ của lịch hẹn sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho chi tiết dịch vụ của lịch hẹn.

### `Infrastructure/Persistence/Repositories/`

- **[BookingRepository.cs](../src/PetSpa.Modules/Booking/Infrastructure/Persistence/Repositories/BookingRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu lịch hẹn qua EF Core.
  - `GetByIdAsync`: Đọc lịch hẹn theo mã và trả kết quả tìm thấy.
  - `GetForUpdateAsync`: Khóa hàng lịch hẹn đến hết giao dịch rồi mới đọc lịch kèm chi tiết (D-28). Yêu cầu đến sau chờ ở câu khóa, nên luôn thấy trạng thái mà yêu cầu trước vừa lưu.
  - `ReadPageAsync`: Áp dụng bộ lọc và cursor rồi đọc lịch hẹn cùng các dòng chi tiết.
  - `InTransactionAsync`: Mở giao dịch, chạy thao tác được truyền vào và xác nhận giao dịch khi hoàn tất.
  - `Add`: Đưa bản ghi mới vào danh sách chờ lưu.
  - `RemoveDetail`: Xóa chi tiết dịch vụ khỏi danh sách được lưu.
  - `SaveChangesAsync`: Ghi các thay đổi đang được theo dõi xuống cơ sở dữ liệu.

### `Infrastructure/Services/`

- **[BookingModuleContract.cs](../src/PetSpa.Modules/Booking/Infrastructure/Services/BookingModuleContract.cs)**: Xử lý thao tác bàn giao dịch vụ, đồng bộ tiến độ và cung cấp dữ liệu tính tiền cho module khác.
  - `GetDetailCareContextsAsync`: Ghép dòng dịch vụ với thú cưng (Customer) và tên dịch vụ (Resource) cho nhân viên thực hiện.
  - `GetSessionGroupsByDetailIdsAsync`: Ánh xạ mỗi mã dòng dịch vụ sang nhóm bàn giao của lịch chứa nó để vận hành theo dõi (D-25). Operation chỉ hỏi các dòng còn trong hàng chờ của mình nên số lịch đọc ra luôn nhỏ.
  - `GetHandoffCandidateAsync`: Đọc lịch và xác định các chi tiết có thể bàn giao hoặc đã bàn giao.
  - `MarkSessionsCreatedAsync`: Ghi mốc đã tạo phiên và tập chi tiết bàn giao trong giao dịch của module gọi.
  - `SyncDetailStatusAsync`: Đồng bộ tiến độ của phiên vào chi tiết lịch hẹn đã bàn giao; lịch được xác định từ chi tiết.
  - `GetBillableBookingAsync`: Đọc lịch hẹn và trả các chi tiết đủ điều kiện tính tiền.
  - `WithBookingAsync`: Chạy thao tác trên lịch hẹn đã biết mã, trong cùng giao dịch PostgreSQL của module gọi.
  - `CanStartHandoff`: Lịch bắt đầu bàn giao được khi: đã CONFIRMED, chưa bàn giao, có ít nhất một dòng chờ thực hiện (ASSIGNED) và các dòng còn lại đều đã hủy.
  - `SelectHandoffDetails`: Lấy các chi tiết đã bàn giao, hoặc các chi tiết còn chờ nếu chưa bàn giao.
  - `ToSessionDetail`: Chuyển chi tiết lịch hẹn sang dữ liệu đồng bộ phiên.
  - `ToHandoff`: Đóng gói thông tin bàn giao và danh sách mã chi tiết đã bàn giao.
  - `GetBillableResult`: Kiểm tra điều kiện tính tiền và xuất các dòng dịch vụ đã hoàn tất.

## Module Billing

### `Application/Abstractions/`

- **[IBillingRepository.cs](../src/PetSpa.Modules/Billing/Application/Abstractions/IBillingRepository.cs)**: Danh sách thao tác database của hóa đơn.

### `Application/Dtos/`

- **[BillingDtos.cs](../src/PetSpa.Modules/Billing/Application/Dtos/BillingDtos.cs)**: Các gói dữ liệu hóa đơn, khoản thu, biên nhận.

### `Application/Services/`

- **[BillingService.cs](../src/PetSpa.Modules/Billing/Application/Services/BillingService.cs)**: Xử lý lập hóa đơn, giảm giá và ghi nhận thanh toán.
  - `CreateAsync`: Lập hóa đơn cho lịch hẹn đã chốt. Gọi lại khi lịch đã có hóa đơn thì trả hóa đơn cũ.
  - `GetAsync`: Đọc chi tiết một hóa đơn.
  - `ReadPageAsync`: Đọc một trang hóa đơn. Repository đọc dư một dòng để biết còn trang sau hay không.
  - `SetDiscountAsync`: Đặt mức giảm giá cho hóa đơn UNPAID; nếu tổng còn 0 đồng thì đóng hóa đơn luôn.
  - `RecordPaymentAsync`: Ghi nhận khoản thu tiền mặt hoặc chuyển khoản và chuyển hóa đơn sang PAID.
  - `SettleFreeInvoiceAsync`: Hóa đơn 0 đồng không có khoản nào để thu nên được đóng ngay sau khi lập (D-16). Nếu bước này lỗi tạm thời, gửi lại yêu cầu lập hóa đơn sẽ đóng tiếp.
  - `CloseFreeInvoiceAsync`: Chuyển hóa đơn 0 đồng sang PAID trong giao dịch đang mở của hóa đơn, không ghi Payment.
  - `FindAfterConcurrentCreateAsync`: Đọc lại hóa đơn mà một yêu cầu song song vừa lập; nếu không có thì báo xung đột với lý do được truyền vào.
  - `IsMoney`: Số tiền hợp lệ: không âm, không vượt giới hạn cột và có tối đa hai chữ số thập phân.
  - `UtcNow`: Giờ UTC hiện tại, đã làm tròn theo độ chính xác micro giây của PostgreSQL.
  - `Invalid`: Tạo kết quả 422 cho một trường không hợp lệ.
  - `ToSummary`: Các hàm Map: chuyển entity sang DTO trả cho client.
  - `ToDetail`: Đổi hóa đơn sang DTO chi tiết.
  - `ToPayment`: Đổi khoản thu sang DTO.
  - `ToReceipt`: Tạo DTO biên nhận sau khi thu tiền.

### `(gốc)`

- **[BillingModule.cs](../src/PetSpa.Modules/Billing/BillingModule.cs)**: Đăng ký cơ sở dữ liệu và các thành phần của module thanh toán.
  - `AddBillingModule`: Đăng ký các dịch vụ của module thanh toán.
  - `MapBillingModuleEndpoint`: Gắn các tuyến hóa đơn.

### `Contracts/`

- **[IBillingModule.cs](../src/PetSpa.Modules/Billing/Contracts/IBillingModule.cs)**: Khai báo truy vấn hóa đơn còn hiệu lực theo mã lịch hẹn cho các module khác.
  - `GetBookingIdsWithActiveInvoicesAsync`: Lấy các mã lịch hẹn có ít nhất một hóa đơn còn hiệu lực.
  - `GetActiveInvoiceStatesAsync`: Lấy trạng thái hóa đơn còn hiệu lực của từng lịch hẹn; lịch chưa có hóa đơn hiệu lực không có trong kết quả.

### `Domain/Entities/`

- **[Invoice.cs](../src/PetSpa.Modules/Billing/Domain/Entities/Invoice.cs)**: Lưu tổng tiền, trạng thái và các dòng chi tiết của hóa đơn cho lịch hẹn.
  - `ActiveForBookings`: Điều kiện lọc hóa đơn còn hiệu lực của các lịch hẹn.
- **[InvoiceItem.cs](../src/PetSpa.Modules/Billing/Domain/Entities/InvoiceItem.cs)**: Lưu dịch vụ, số lượng, đơn giá và thành tiền của từng dòng hóa đơn.
- **[Payment.cs](../src/PetSpa.Modules/Billing/Domain/Entities/Payment.cs)**: Lưu số tiền, phương thức và trạng thái của từng lần thanh toán hóa đơn.

### `Domain/Enums/`

- **[InvoiceStatus.cs](../src/PetSpa.Modules/Billing/Domain/Enums/InvoiceStatus.cs)**: Khai báo các trạng thái được lưu cho hóa đơn.
- **[PaymentMethod.cs](../src/PetSpa.Modules/Billing/Domain/Enums/PaymentMethod.cs)**: Khai báo các phương thức thanh toán được hỗ trợ.
- **[PaymentStatus.cs](../src/PetSpa.Modules/Billing/Domain/Enums/PaymentStatus.cs)**: Khai báo các trạng thái được lưu cho giao dịch thanh toán.

### `Endpoints/`

- **[BillingEndpoints.cs](../src/PetSpa.Modules/Billing/Endpoints/BillingEndpoints.cs)**: Các tuyến HTTP của hóa đơn.
  - `MapBillingEndpoints`: Khai báo các tuyến /api/invoices và quyền lễ tân/quản lý.
  - `ListAsync`: Kiểm tra bộ lọc rồi trả một trang hóa đơn.
  - `GetAsync`: Trả chi tiết một hóa đơn.
  - `CreateAsync`: Nhận bookingId và yêu cầu lập hóa đơn.
  - `UpdateAsync`: Đặt số tiền giảm giá.
  - `RecordPaymentAsync`: Ghi nhận một lần thu tiền.
  - `ParseEnum`: Đổi chuỗi thành enum; chuỗi không hợp lệ trả null.

### `Endpoints/Requests/`

- **[BillingRequests.cs](../src/PetSpa.Modules/Billing/Endpoints/Requests/BillingRequests.cs)**: Dữ liệu gửi lên khi lập hóa đơn, giảm giá, thu tiền.

### `Infrastructure/Persistence/`

- **[BillingDbContext.cs](../src/PetSpa.Modules/Billing/Infrastructure/Persistence/BillingDbContext.cs)**: Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module thanh toán.
  - `BillingDbContext`: Khởi tạo DbContext với cấu hình được cung cấp.
  - `OnModelCreating`: Cấu hình mô hình dữ liệu của DbContext.
- **[BillingRepository.cs](../src/PetSpa.Modules/Billing/Infrastructure/Persistence/BillingRepository.cs)**: Truy vấn database cho hóa đơn.
  - `FindActiveAsync`: Tìm hóa đơn còn hiệu lực của một lịch hẹn.
  - `GetAsync`: Đọc hóa đơn kèm dòng dịch vụ và khoản thu.
  - `ReadPageAsync`: Lọc và đọc một trang hóa đơn.
  - `TryAddAsync`: Lưu hóa đơn mới; trả false nếu lịch đã có hóa đơn hiệu lực.
  - `WithInvoiceAsync`: Mở giao dịch, tải hóa đơn kèm dòng dịch vụ và khoản thu rồi chạy thao tác; chỉ commit khi thao tác thành công.
  - `SaveAsync`: Lưu thay đổi xuống database.
  - `Details`: Truy vấn hóa đơn kèm dòng dịch vụ và khoản thu.
  - `IsTransient`: Nhận biết lỗi database tạm thời.

### `Infrastructure/Persistence/Configurations/`

- **[InvoiceConfiguration.cs](../src/PetSpa.Modules/Billing/Infrastructure/Persistence/Configurations/InvoiceConfiguration.cs)**: Ánh xạ hóa đơn sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho hóa đơn.
- **[InvoiceItemConfiguration.cs](../src/PetSpa.Modules/Billing/Infrastructure/Persistence/Configurations/InvoiceItemConfiguration.cs)**: Ánh xạ dòng chi tiết hóa đơn sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho dòng chi tiết hóa đơn.
- **[PaymentConfiguration.cs](../src/PetSpa.Modules/Billing/Infrastructure/Persistence/Configurations/PaymentConfiguration.cs)**: Ánh xạ giao dịch thanh toán sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho giao dịch thanh toán.

### `Infrastructure/Services/`

- **[BillingModuleContract.cs](../src/PetSpa.Modules/Billing/Infrastructure/Services/BillingModuleContract.cs)**: Xử lý truy vấn những lịch hẹn đã có hóa đơn còn hiệu lực.
  - `GetBookingIdsWithActiveInvoicesAsync`: Lấy các mã lịch hẹn có ít nhất một hóa đơn còn hiệu lực.
  - `GetActiveInvoiceStatesAsync`: Lấy trạng thái hóa đơn còn hiệu lực của từng lịch hẹn; ux_invoice_active_booking bảo đảm mỗi lịch có tối đa một.

## Module Auth

### `Application/Abstractions/`

- **[IAccountRepository.cs](../src/PetSpa.Modules/Auth/Application/Abstractions/IAccountRepository.cs)**: Khai báo các thao tác đọc và ghi tài khoản đăng nhập mà tầng nghiệp vụ sử dụng.
- **[ITokens.cs](../src/PetSpa.Modules/Auth/Application/Abstractions/ITokens.cs)**: Khai báo việc phát hành và kiểm tra các loại mã mà tầng nghiệp vụ xác thực sử dụng.

### `Application/Services/`

- **[AccountService.cs](../src/PetSpa.Modules/Auth/Application/Services/AccountService.cs)**: Xử lý cấp mã kích hoạt cho khách hàng và quản lý tài khoản đăng nhập.
  - `IssueActivationAsync`: Phát hành mã kích hoạt cho hồ sơ khách hàng đang hoạt động; trả null nếu không đủ điều kiện.
  - `RegisterAsync`: Kiểm tra mã kích hoạt và liên kết tài khoản mới với hồ sơ khách hàng.
  - `IssuePasswordResetAsync`: Phát hành mã đặt lại mật khẩu cho khách đã có tài khoản đang bật; trả null nếu không đủ điều kiện.
  - `ResetCustomerPasswordAsync`: Đặt mật khẩu mới bằng mã còn hiệu lực, gỡ khóa tạm và thu hồi mọi phiên cũ của khách.
  - `ChangeOwnPasswordAsync`: Tài khoản đang đăng nhập tự đổi mật khẩu: phải nhập đúng mật khẩu hiện tại, thành công thì thu hồi mọi token cũ. Forbidden = phiên không còn hợp lệ; Invalid = mật khẩu hiện tại sai hoặc mật khẩu mới trùng mật khẩu cũ.
  - `CreateStaffAsync`: Tạo tài khoản đăng nhập cho nhân viên thuộc phạm vi quản lý.
  - `UpdateStaffAsync`: Đổi mật khẩu hoặc bật/tắt đăng nhập của tài khoản nhân viên.
  - `CanDeactivateAdminAsync`: Trả true nếu được phép vô hiệu hóa tài khoản admin `staffId` mà hệ thống vẫn còn admin đăng nhập được.
  - `CanActAsync`: Kiểm tra lại quyền quản lý tài khoản: vai trò trong token và phiên đăng nhập còn hợp lệ.
  - `GetRole`: Đọc vai trò của người thao tác từ JWT.
  - `InsertAsync`: Băm mật khẩu, lưu tài khoản và trả xung đột nếu vi phạm ràng buộc duy nhất.
- **[LoginService.cs](../src/PetSpa.Modules/Auth/Application/Services/LoginService.cs)**: Xử lý xác minh mật khẩu, phát hành và thu hồi JWT.
  - `LoginAsync`: Xác minh thông tin đăng nhập, phát hành JWT và ghi nhận lần đăng nhập. Trả null nếu đăng nhập thất bại.
  - `RecordFailedLoginAsync`: Tăng số lần sai trong một câu UPDATE nguyên tử; đủ MaxFailedLogins thì khóa tạm và đếm lại từ 0. Làm trong DB (không đọc - sửa - ghi ở C#) để hai lần sai cùng lúc không ghi đè nhau.
  - `ValidateAsync`: Đối chiếu JWT đã xác thực với trạng thái tài khoản và hồ sơ hiện tại. Chữ ký JWT hợp lệ chưa đủ: token có thể đã bị thu hồi (đăng xuất, đổi mật khẩu, hồ sơ bị khóa).
  - `LogoutAsync`: Tăng phiên bản token để thu hồi các JWT hiện tại của tài khoản.
  - `GetActiveProfileAsync`: Lấy hồ sơ đang hoạt động tương ứng với loại tài khoản.
  - `CanLogin`: Kiểm tra tài khoản đã bật và đã hết thời gian khóa, nếu có.
  - `ReadSession`: Đọc mã tài khoản và phiên bản token từ JWT; trả false nếu thiếu, trùng hoặc sai định dạng.
  - `TryReadSingleNumber`: Token phải có đúng một claim loại `type`, và giá trị của nó là số nguyên không âm.

### `(gốc)`

- **[AuthModule.cs](../src/PetSpa.Modules/Auth/AuthModule.cs)**: Đăng ký cơ sở dữ liệu và các thành phần của module xác thực.
  - `AddAuthModule`: Đăng ký DbContext và các dịch vụ cần dùng cho module xác thực.
  - `IsDatabaseUnavailable`: Chỉ lỗi kết nối hoặc lỗi PostgreSQL tạm thời; lỗi ràng buộc (PostgresException không tạm thời) không tính.
  - `LimitByIp`: Áp dụng giới hạn theo địa chỉ IP kết nối và số yêu cầu trong mỗi cửa sổ.
  - `MapAuthModuleEndpoint`: Gắn các nhóm tuyến API của module xác thực.

### `Domain/Entities/`

- **[Account.cs](../src/PetSpa.Modules/Auth/Domain/Entities/Account.cs)**: Lưu thông tin đăng nhập, liên kết hồ sơ và phiên bản token của tài khoản.

### `Endpoints/`

- **[AuthEndpoints.cs](../src/PetSpa.Modules/Auth/Endpoints/AuthEndpoints.cs)**: Đăng ký các tuyến đăng ký, đăng nhập, đăng xuất, kích hoạt và quản trị tài khoản.
  - `MapAuthEndpoints`: Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho xác thực.
  - `RegisterAsync`: Kiểm tra số điện thoại, mật khẩu và mã kích hoạt rồi yêu cầu đăng ký khách hàng.
  - `LoginAsync`: Đọc thông tin đăng nhập, gọi dịch vụ xác thực và trả token hoặc mã 401.
  - `LogoutAsync`: Yêu cầu thu hồi phiên đăng nhập và trả mã HTTP tương ứng.
  - `ChangePasswordAsync`: Kiểm tra dữ liệu rồi yêu cầu tài khoản đang đăng nhập đổi mật khẩu của chính mình.
  - `IssueActivationAsync`: Cấp mã kích hoạt theo mã khách hàng và trả mã 404 nếu hồ sơ không đủ điều kiện.
  - `IssuePasswordResetAsync`: Cấp mã đặt lại mật khẩu cho khách đã được xác minh tại quầy.
  - `ResetPasswordAsync`: Đặt mật khẩu mới bằng mã quầy cấp; mọi lý do từ chối trả cùng một lỗi để không lộ tài khoản có tồn tại hay không.
  - `CreateStaffAsync`: Kiểm tra mã và mật khẩu rồi gửi yêu cầu tạo tài khoản nhân viên.
  - `UpdateStaffAsync`: Kiểm tra dữ liệu trước khi yêu cầu đổi mật khẩu hoặc bật, tắt tài khoản nhân viên.
  - `StaffChangeResult`: Đổi kết quả thay đổi tài khoản nhân viên thành mã HTTP phù hợp.
  - `ValidNewPassword`: Kiểm tra độ dài mật khẩu mới.
  - `InvalidRegistration`: Trả cùng một lỗi đăng ký cho các trường hợp dữ liệu xác minh không hợp lệ.
  - `InvalidStaffAccount`: Trả lỗi dữ liệu tài khoản nhân viên, kèm quy tắc độ dài mật khẩu.

### `Endpoints/Requests/`

- **[LoginRequest.cs](../src/PetSpa.Modules/Auth/Endpoints/Requests/LoginRequest.cs)**: Định nghĩa dữ liệu gửi lên khi đăng nhập.

### `Infrastructure/Authorization/`

- **[AuthorizationRegistration.cs](../src/PetSpa.Modules/Auth/Infrastructure/Authorization/AuthorizationRegistration.cs)**: Đăng ký các chính sách xác thực và phân quyền dùng chung cho các tuyến API.
  - `AddAuthPolicies`: Đăng ký các chính sách phân quyền.
  - `AddClaimsPolicy`: Tạo chính sách yêu cầu tài khoản đã xác thực và thỏa điều kiện đọc từ claim.

### `Infrastructure/Configuration/`

- **[JwtOptions.cs](../src/PetSpa.Modules/Auth/Infrastructure/Configuration/JwtOptions.cs)**: Định nghĩa cấu hình khóa ký, bên phát hành, đối tượng nhận và thời hạn JWT.

### `Infrastructure/Persistence/`

- **[AuthDbContext.cs](../src/PetSpa.Modules/Auth/Infrastructure/Persistence/AuthDbContext.cs)**: Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module xác thực.
  - `OnModelCreating`: Ánh xạ bảng tài khoản và ràng buộc mỗi tài khoản liên kết đúng một loại hồ sơ.

### `Infrastructure/Persistence/Repositories/`

- **[AccountRepository.cs](../src/PetSpa.Modules/Auth/Infrastructure/Persistence/Repositories/AccountRepository.cs)**: Triển khai các thao tác đọc và ghi tài khoản đăng nhập qua EF Core.
  - `BeginWriteAsync`: Mở giao dịch ghi cho tài khoản.
  - `GetByPhoneAsync`: Đọc tài khoản theo số đăng nhập, không theo dõi thay đổi.
  - `GetByIdAsync`: Đọc tài khoản theo mã, không theo dõi thay đổi.
  - `GetByCustomerAsync`: Đọc tài khoản của khách hàng, không theo dõi thay đổi.
  - `ExistsForCustomerAsync`: Khách hàng đã có tài khoản hay chưa.
  - `GetTrackedCustomerByPhoneAsync`: Tải tài khoản khách hàng theo số đăng nhập (có theo dõi thay đổi) để cập nhật.
  - `GetTrackedEnabledAsync`: Tải tài khoản đang bật theo mã (có theo dõi thay đổi) để cập nhật.
  - `GetTrackedByStaffAsync`: Tải tài khoản nhân viên (có theo dõi thay đổi) để cập nhật.
  - `TryRecordLoginAsync`: Ghi lần đăng nhập và đặt lại bộ đếm sai bằng một câu UPDATE có điều kiện. Điều kiện WHERE bảo đảm tài khoản chưa bị đổi (mật khẩu, TokenVersion, bật/tắt, khóa) từ lúc đọc; nếu đã bị đổi thì không có dòng nào được cập nhật.
  - `RecordFailedLoginAsync`: Tăng số lần sai trong một câu UPDATE nguyên tử; đủ `maxAttempts` thì khóa tạm và đếm lại từ 0. Tài khoản đang bị khóa tạm thì không đếm thêm.
  - `TryRevokeTokensAsync`: Tăng TokenVersion nếu nó vẫn bằng `version`; trả false nếu đã bị đổi.
  - `LockByStaffAsync`: Khóa hàng tài khoản của các nhân viên theo mã tăng dần, giữ đến khi giao dịch của bên gọi kết thúc.
  - `GetStaffIdsAbleToLogInAsync`: Trong các nhân viên cho trước, lấy mã của những người có tài khoản đang bật và không bị khóa tạm.
  - `TryInsertAsync`: Thêm tài khoản mới; trùng số đăng nhập hoặc hồ sơ đã có tài khoản thì PostgreSQL báo lỗi unique.
  - `TrySaveAsync`: Lưu tài khoản đang theo dõi. TokenVersion là concurrency token: nếu yêu cầu khác vừa đổi nó thì EF báo xung đột.

### `Infrastructure/Services/`

- **[AccountLoginPhones.cs](../src/PetSpa.Modules/Auth/Infrastructure/Services/AccountLoginPhones.cs)**: Cập nhật số đăng nhập theo số điện thoại hồ sơ trong giao dịch của module gọi (D-17).
  - `TryChangeForCustomerAsync`: Đổi số đăng nhập của tài khoản khách.
  - `TryChangeForStaffAsync`: Đổi số đăng nhập của tài khoản nhân viên.
  - `TryChangeAsync`: Hồ sơ chưa có tài khoản thì không có dòng nào để sửa và vẫn coi là thành công. Phiên đang dùng không bị thu hồi vì mật khẩu và quyền không đổi.

### `Infrastructure/Tokens/`

- **[ActivationTokens.cs](../src/PetSpa.Modules/Auth/Infrastructure/Tokens/ActivationTokens.cs)**: Định nghĩa phát hành và kiểm tra mã kích hoạt cho khách hàng.
  - `Issue`: Tạo mã kích hoạt có thời hạn từ thông tin hồ sơ khách hàng.
  - `Matches`: Giải mã và đối chiếu mã kích hoạt với hồ sơ khách hàng hiện tại.
  - `Payload`: Ghép mã khách hàng và số điện thoại thành dữ liệu được bảo vệ.
- **[JwtTokenService.cs](../src/PetSpa.Modules/Auth/Infrastructure/Tokens/JwtTokenService.cs)**: Xử lý tạo JWT có chữ ký và thời hạn từ các claim.
  - `Generate`: Tạo JWT có chữ ký, mã định danh và thời điểm hết hạn.
- **[PasswordResetTokens.cs](../src/PetSpa.Modules/Auth/Infrastructure/Tokens/PasswordResetTokens.cs)**: Định nghĩa phát hành và kiểm tra mã đặt lại mật khẩu cho khách hàng (D-20).
  - `Issue`: Mã gắn với phiên bản token của tài khoản. Đặt lại mật khẩu tăng phiên bản nên mỗi mã chỉ dùng được một lần.
  - `Matches`: Giải mã và đối chiếu mã đặt lại mật khẩu.
  - `Payload`: Ghép dữ liệu được bảo vệ bên trong mã.

## Module Operation

### `Application/Abstractions/`

- **[IRoomRepository.cs](../src/PetSpa.Modules/Operation/Application/Abstractions/IRoomRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu phòng dịch vụ mà tầng nghiệp vụ sử dụng.
- **[IServiceSessionRepository.cs](../src/PetSpa.Modules/Operation/Application/Abstractions/IServiceSessionRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu phiên dịch vụ mà tầng nghiệp vụ sử dụng.
- **[IStaffAssignmentRepository.cs](../src/PetSpa.Modules/Operation/Application/Abstractions/IStaffAssignmentRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu phân công nhân viên mà tầng nghiệp vụ sử dụng.
- **[IStaffNotificationRepository.cs](../src/PetSpa.Modules/Operation/Application/Abstractions/IStaffNotificationRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu thông báo nội bộ của nhân viên mà tầng nghiệp vụ sử dụng.
- **[IStaffRepository.cs](../src/PetSpa.Modules/Operation/Application/Abstractions/IStaffRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu nhân viên mà tầng nghiệp vụ sử dụng.
- **[IStaffShiftRepository.cs](../src/PetSpa.Modules/Operation/Application/Abstractions/IStaffShiftRepository.cs)**: Khai báo các thao tác truy vấn và ghi dữ liệu ca làm của nhân viên mà tầng nghiệp vụ sử dụng.

### `Application/`

- **[PersonalDateWindow.cs](../src/PetSpa.Modules/Operation/Application/PersonalDateWindow.cs)**: Khoảng ngày (giờ Việt Nam) dùng cho các danh sách cá nhân /api/me, để không trả toàn bộ lịch sử (D-18).
  - `TryRead`: Bỏ trống cả hai thì lấy quanh hôm nay; gửi một đầu thì đầu kia cách một khoảng bằng mặc định.

### `Application/Services/`

- **[CurrentSessionQueue.cs](../src/PetSpa.Modules/Operation/Application/Services/CurrentSessionQueue.cs)**: Quy tắc giữ nhóm phiên trong hàng chờ của quầy (OPS-21, D-25).
  - `Classify`: Phân loại một nhóm theo trạng thái lịch, phiên còn mở và hóa đơn hiệu lực (nếu có). Chỉ đóng khi kết quả không thể đổi nữa: lịch đã hủy, lịch đã chốt mà không có dịch vụ hoàn thành (D-24, không lập hóa đơn) hoặc hóa đơn đã PAID (chưa có nghiệp vụ hủy hay hoàn tiền hóa đơn PAID, D-15).
- **[RoomService.cs](../src/PetSpa.Modules/Operation/Application/Services/RoomService.cs)**: Xử lý quản lý phòng và tra tình trạng sử dụng theo thời gian.
  - `GetAllRoomAsync`: Lấy danh sách phòng theo quyền điều phối vận hành.
  - `GetRoomAsync`: Đọc một phòng theo mã.
  - `CreateRoomAsync`: Kiểm tra quyền và dữ liệu trước khi yêu cầu tạo phòng.
  - `UpdateRoomAsync`: Kiểm tra quyền, mã phòng và trạng thái trước khi cập nhật.
  - `ValidateText`: Bỏ khoảng trắng đầu cuối; báo lỗi nếu thiếu, rỗng hoặc vượt độ dài cột.
  - `GetAvailableRoomsAsync`: OPS-04: Tra phòng trống tại thời điểm hiện tại hoặc theo khoảng thời gian.
  - `GetUnavailableRoomsAsync`: OPS-04: Tra phòng không khả dụng tại thời điểm hiện tại hoặc theo khoảng thời gian.
  - `QueryRoomsByTimeAsync`: Tra phòng theo tình trạng sử dụng tại thời điểm hiện tại hoặc theo khoảng giờ.
- **[ServiceSessionGroupService.cs](../src/PetSpa.Modules/Operation/Application/Services/ServiceSessionGroupService.cs)**: Xử lý bàn giao lịch hẹn thành nhóm phiên và theo dõi tiến độ nhóm.
  - `CreateAsync`: Bàn giao: tạo mỗi dòng dịch vụ của lịch hẹn một phiên (phòng + khung giờ dự kiến). Phiên ở Operation và mốc bàn giao ở Booking được ghi trong cùng một giao dịch.
  - `GetCurrentAsync`: Đọc trang nhóm phiên hiện tại, ghép lịch hẹn với các phiên dịch vụ. D-25: chỉ đọc các phiên còn trong hàng chờ, nên số lần gọi database cố định, không phụ thuộc độ dài lịch sử.
  - `ToCurrentGroup`: Tổng hợp số phiên theo trạng thái và xác định quầy đã có thể chốt lịch hoặc lập hóa đơn chưa.
  - `ToResponse`: Ánh xạ nhóm phiên vừa bàn giao sang phản hồi HTTP.
  - `ToDatabaseUtc`: Đổi giờ client gửi lên về UTC rồi làm tròn theo độ chính xác của DB.
- **[ServiceSessionService.cs](../src/PetSpa.Modules/Operation/Application/Services/ServiceSessionService.cs)**: Xử lý tra cứu, lên lịch và đồng bộ trạng thái phiên dịch vụ.
  - `GetByIdAsync`: OPS-07C: Xem chi tiết phiên dịch vụ (kiểm tra lại quyền phân công còn hiệu lực đối với nhân viên).
  - `LoadCareAsync`: Đọc thông tin chăm sóc theo mã dòng dịch vụ; dòng không đọc được thì bỏ qua thay vì làm hỏng phiên.
  - `PatchAsync`: PATCH phiên: điều phối phòng/giờ (OPS-06A) hoặc chuyển trạng thái bắt đầu/hoàn tất (OPS-08). Hai nhóm thao tác do hai vai trò khác nhau thực hiện nên không gửi chung trong một yêu cầu.
  - `UpdateAsync`: OPS-06A: Điều chỉnh phòng và khung giờ dự kiến cho phiên WAITING; trường không gửi giữ nguyên.
  - `CheckAssignedStaffAsync`: Kiểm tra từng nhân viên đang được giao: còn hoạt động, có ca bao phủ khung giờ mới và không trùng phiên khác. Trả thông báo lỗi đầu tiên gặp phải, hoặc null nếu mọi người đều ổn.
  - `ReportIncidentAsync`: D-24: báo sự cố khiến dịch vụ không thể thực hiện. Lịch đã check-in không được hủy dịch vụ, nên phiên WAITING hoặc IN_PROGRESS chỉ dừng qua nghiệp vụ này, kèm lý do và người báo. Quầy (lễ tân, quản lý) hoặc nhân viên đang được giao phiên được báo; báo lại phiên đã dừng trả kết quả cũ.
  - `ChangeStatusAsync`: Đổi trạng thái phiên (WAITING -> IN_PROGRESS, IN_PROGRESS -> COMPLETED) và đồng bộ dòng dịch vụ ở Booking trong cùng giao dịch.
  - `GetMyAssignedSessionsAsync`: OPS-11: Lấy danh sách các phiên dịch vụ có phân công còn hiệu lực của nhân viên đang đăng nhập. Phiên chưa xong luôn có mặt; phiên đã hoàn tất hoặc dừng vì sự cố chỉ lấy trong khoảng ngày.
  - `IsAssignedTo`: Nhân viên có phân công còn hiệu lực (chưa bị thu hồi) trên phiên hay không.
  - `JoinNames`: Nối họ tên nhân viên bằng dấu phẩy để đưa vào thông báo lỗi.
  - `GetActiveStaffIds`: Lấy và sắp xếp mã nhân viên của các phân công còn hiệu lực.
  - `ToResponse`: Chuyển dữ liệu phiên dịch vụ sang cấu trúc phản hồi HTTP.
- **[StaffAssignmentService.cs](../src/PetSpa.Modules/Operation/Application/Services/StaffAssignmentService.cs)**: Xử lý phân công, đổi và thu hồi người phụ trách phiên dịch vụ.
  - `AssignAsync`: OPS-07: Phân công nhân viên cho phiên WAITING và tự động tạo 1 thông báo chưa đọc trong cùng transaction.
  - `ReassignAsync`: OPS-07A: Đổi nhân viên phụ trách phân công, lưu lịch sử thu hồi người cũ và gửi thông báo cho người mới.
  - `RevokeAsync`: OPS-07B: Hủy phân công mềm trên phiên WAITING (lưu lịch sử và thu hồi quyền nhân viên cũ).
  - `ValidateStaffEligibilityAsync`: Kiểm tra nhân viên đang hoạt động, có ca bao phủ và không trùng phân công. Trả về một cặp (tuple) gồm hai giá trị: đủ điều kiện thì (nhân viên, null); không đủ thì (null, kết quả lỗi).
  - `ToResponse`: Ánh xạ phân công, người phụ trách và dữ liệu phiên sang phản hồi.
- **[StaffNotificationService.cs](../src/PetSpa.Modules/Operation/Application/Services/StaffNotificationService.cs)**: Xử lý gửi nhắc việc, quản lý thông báo phân công và trạng thái đã đọc.
  - `CreateAssignmentNotificationAsync`: Nghiệp vụ nội bộ tạo đúng 1 thông báo chưa đọc; tham gia cùng transaction hiện tại nếu có.
  - `SendReminderAsync`: OPS-07C: Gửi nhắc việc thủ công cho một phân công còn hiệu lực trên phiên WAITING.
  - `GetMyNotificationsAsync`: OPS-07C & OPS-11: Lấy một trang thông báo mới nhất và tổng số chưa đọc của nhân viên đang đăng nhập.
  - `UpdateAsync`: OPS-07C: PATCH thông báo của nhân viên sở hữu; hiện chỉ hỗ trợ isRead = true (đánh dấu đã đọc).
  - `BuildNotificationContent`: Tạo tiêu đề và nội dung theo loại thông báo, mã phiên và tên phòng.
  - `ToResponse`: Ánh xạ thông báo và thông tin phân công liên quan sang phản hồi.
- **[StaffService.cs](../src/PetSpa.Modules/Operation/Application/Services/StaffService.cs)**: Xử lý quản lý hồ sơ, quyền và khả năng nhận việc của nhân viên.
  - `GetStaffsAsync`: Đọc danh sách hồ sơ nhân viên theo quyền quản lý.
  - `GetStaffByIdAsync`: Đọc hồ sơ nhân viên theo mã.
  - `GetMyProfileAsync`: Đọc hồ sơ của chính nhân sự đang đăng nhập (mọi role nhân sự, không cần quyền quản lý).
  - `UpdateMyProfileAsync`: Nhân sự tự sửa hồ sơ của mình; role, trạng thái và chức vụ chỉ quản lý/admin đổi được qua PATCH /api/staff/{id}.
  - `CreateStaffAsync`: Tạo và lưu nhân viên.
  - `UpdateStaffAsync`: Cập nhật dữ liệu được gửi cho nhân viên.
  - `DeleteStaffAsync`: Vô hiệu hóa nhân viên (chuyển sang INACTIVE, không xóa khỏi DB).
  - `ChangeStaffAsync`: Kiểm tra quyền và các quy tắc nghiệp vụ, rồi gọi `save` để lưu thay đổi nhân viên trong một giao dịch. role/status: giá trị mới mà yêu cầu muốn gán (null = không đổi).
  - `FindPendingWorkAsync`: Mô tả việc còn dang dở của nhân viên: phân công còn hiệu lực trên phiên chưa xong, ca đang làm, hoặc ca đã lên lịch từ hôm nay (giờ Việt Nam) trở đi. Trả null nếu không còn gì.
  - `CanManage`: So sánh quyền của người thao tác với vai trò nhân viên cần quản lý.
  - `GetAvailabilityAsync`: Kiểm tra quyền và khoảng giờ, sau đó tra nhân viên theo mức độ khả dụng.
- **[StaffShiftService.cs](../src/PetSpa.Modules/Operation/Application/Services/StaffShiftService.cs)**: Xử lý quản lý lịch ca và ghi nhận thời điểm làm việc thực tế.
  - `GetMyStaffShiftsAsync`: OPS-21: ca của nhân viên đang đăng nhập trong khoảng ngày; ca đang làm luôn có mặt để kết thúc được.
  - `GetPageAsync`: OPS-03 & OPS-03A: Lấy danh sách ca làm có lọc và phân trang bằng cursor.
  - `CreateAsync`: OPS-03B: Tạo ca làm mới ở trạng thái SCHEDULED.
  - `PatchAsync`: PATCH ca làm: điều chỉnh lịch (OPS-03C) hoặc chuyển trạng thái vào ca/kết thúc ca (OPS-03E). Hai nhóm thao tác do hai vai trò khác nhau thực hiện nên không gửi chung trong một yêu cầu.
  - `UpdateAsync`: OPS-03C: Điều chỉnh ngày hoặc khung giờ của ca làm đang ở trạng thái SCHEDULED; trường không gửi giữ nguyên.
  - `CancelAsync`: OPS-03D: Hủy mềm ca làm (Soft Cancel) bằng cách đặt Status = CANCELLED.
  - `StartAsync`: OPS-03E: Ghi nhận vào ca (SCHEDULED -> WORKING).
  - `FinishAsync`: OPS-03E: Ghi nhận kết thúc ca (WORKING -> COMPLETED).
  - `ValidateShiftDateAndTime`: Ghi lỗi nếu ngày hoặc cặp giờ bắt đầu và kết thúc ca không hợp lệ.
  - `TryParseShiftStatus`: Chuyển tên trạng thái thành giá trị ca làm được hỗ trợ.
  - `EncodeCursor`: Mã hóa ngày, giờ bắt đầu và mã ca thành khóa phân trang dạng "yyyy-MM-dd|HH:mm:ss.fffffff|id" (Base64Url).
  - `TryDecodeCursor`: Giải mã cursor và kiểm tra ba phần: ngày, giờ bắt đầu và mã ca.
  - `ToResponse`: Ánh xạ ca làm, thông tin nhân viên và các mốc làm việc sang phản hồi. Tên nhân viên lấy từ tham số nếu có, nếu không thì từ Staff đã nạp kèm ca.

### `Application/Validators/`

- **[StaffRequestValidators.cs](../src/PetSpa.Modules/Operation/Application/Validators/StaffRequestValidators.cs)**: Khai báo quy tắc kiểm tra dữ liệu gửi lên khi tạo hoặc sửa hồ sơ nhân viên.
  - `RequiredText`: Văn bản bắt buộc, không vượt độ dài sau khi bỏ khoảng trắng hai đầu.
  - `StaffEmail`: Quy tắc kiểm tra email nhân viên.
  - `StaffPhone`: Số điện thoại nhân viên cũng là số đăng nhập nên dùng cùng quy tắc với tài khoản.
  - `NotInFuture`: Quy tắc: ngày không được ở tương lai.
  - `CreateStaffRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.
  - `UpdateMyProfileRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.
  - `UpdateStaffRequestValidator`: Khai báo quy tắc kiểm tra cho yêu cầu tương ứng.

### `Domain/Entities/`

- **[Room.cs](../src/PetSpa.Modules/Operation/Domain/Entities/Room.cs)**: Định nghĩa phòng dịch vụ.
- **[ServiceSession.cs](../src/PetSpa.Modules/Operation/Domain/Entities/ServiceSession.cs)**: Định nghĩa phiên dịch vụ.
- **[Staff.cs](../src/PetSpa.Modules/Operation/Domain/Entities/Staff.cs)**: Định nghĩa nhân viên.
- **[StaffAssignment.cs](../src/PetSpa.Modules/Operation/Domain/Entities/StaffAssignment.cs)**: Định nghĩa phân công nhân viên.
- **[StaffNotification.cs](../src/PetSpa.Modules/Operation/Domain/Entities/StaffNotification.cs)**: Định nghĩa thông báo nội bộ của nhân viên.
- **[StaffShift.cs](../src/PetSpa.Modules/Operation/Domain/Entities/StaffShift.cs)**: Định nghĩa ca làm của nhân viên.

### `Domain/Enums/`

- **[RoomStatus.cs](../src/PetSpa.Modules/Operation/Domain/Enums/RoomStatus.cs)**: Khai báo các trạng thái được lưu cho phòng dịch vụ.
- **[ServiceSessionStatus.cs](../src/PetSpa.Modules/Operation/Domain/Enums/ServiceSessionStatus.cs)**: Khai báo các trạng thái được lưu cho phiên dịch vụ.
- **[StaffNotificationType.cs](../src/PetSpa.Modules/Operation/Domain/Enums/StaffNotificationType.cs)**: Khai báo các loại thông báo giao việc, đổi phân công và nhắc việc.
- **[StaffRole.cs](../src/PetSpa.Modules/Operation/Domain/Enums/StaffRole.cs)**: Khai báo các vai trò nghiệp vụ của nhân viên.
- **[StaffShiftStatus.cs](../src/PetSpa.Modules/Operation/Domain/Enums/StaffShiftStatus.cs)**: Khai báo các trạng thái được lưu cho ca làm của nhân viên.
- **[StaffStatus.cs](../src/PetSpa.Modules/Operation/Domain/Enums/StaffStatus.cs)**: Khai báo các trạng thái được lưu cho nhân viên.

### `Endpoints/`

- **[MeEndpoints.cs](../src/PetSpa.Modules/Operation/Endpoints/MeEndpoints.cs)**: Đăng ký các tuyến để nhân viên xem ca làm, phiên được giao và thông báo của mình.
  - `MapMeEndpoints`: Đăng ký các route đọc dữ liệu cá nhân và đánh dấu thông báo đã đọc.
  - `GetMyProfileAsync`: Đọc hồ sơ của tôi.
  - `UpdateMyProfileAsync`: Sửa một phần hồ sơ của tôi; không đổi được role, trạng thái, chức vụ.
  - `GetMyStaffShiftsAsync`: Ca của tôi theo khoảng ngày giờ Việt Nam; mặc định 7 ngày trước đến 30 ngày sau hôm nay.
  - `GetMyServiceSessionsAsync`: OPS-11: Lấy danh sách phiên dịch vụ có phân công còn hiệu lực của nhân viên đăng nhập.
  - `GetMyNotificationsAsync`: OPS-07C & OPS-11: Lấy danh sách thông báo và số chưa đọc của nhân viên đăng nhập.
  - `UpdateNotificationAsync`: OPS-07C: Cập nhật thông báo của nhân viên; body {"isRead": true} đánh dấu đã đọc.

### `Endpoints/Requests/`

- **[AssignStaffRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/AssignStaffRequest.cs)**: Định nghĩa yêu cầu phân công nhân viên phụ trách phiên.
- **[CreateRoomRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/CreateRoomRequest.cs)**: Định nghĩa dữ liệu gửi lên khi tạo phòng dịch vụ; tầng nghiệp vụ kiểm tra bắt buộc và độ dài.
- **[CreateServiceSessionGroupRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/CreateServiceSessionGroupRequest.cs)**: Định nghĩa yêu cầu tạo nhóm phiên và kế hoạch phòng, giờ cho từng chi tiết lịch.
- **[CreateStaffRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/CreateStaffRequest.cs)**: Định nghĩa dữ liệu gửi lên khi tạo nhân viên.
- **[CreateStaffShiftRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/CreateStaffShiftRequest.cs)**: Định nghĩa dữ liệu gửi lên khi tạo ca làm của nhân viên.
- **[ReassignStaffRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/ReassignStaffRequest.cs)**: Định nghĩa yêu cầu thay nhân viên phụ trách một phân công.
- **[RemindAssignmentRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/RemindAssignmentRequest.cs)**: Định nghĩa yêu cầu nhắc việc cho một phân công.
- **[ReportIncidentRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/ReportIncidentRequest.cs)**: Định nghĩa body của POST /api/service-sessions/{id}/incident: lý do khiến dịch vụ không thể thực hiện (D-24).
- **[UpdateMyProfileRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/UpdateMyProfileRequest.cs)**: Định nghĩa dữ liệu nhân sự tự sửa hồ sơ của mình; không có role, status, chức vụ, ngày vào làm hay ghi chú nội bộ.
- **[UpdateNotificationRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/UpdateNotificationRequest.cs)**: Định nghĩa body của PATCH /api/me/notifications/{id}; hiện chỉ hỗ trợ đánh dấu đã đọc.
- **[UpdateRoomRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/UpdateRoomRequest.cs)**: Định nghĩa dữ liệu gửi lên khi cập nhật một phần phòng dịch vụ; trường không gửi giữ nguyên.
- **[UpdateServiceSessionRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/UpdateServiceSessionRequest.cs)**: Định nghĩa body của PATCH /api/service-sessions/{id}: trường không gửi giữ nguyên giá trị.
- **[UpdateStaffRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/UpdateStaffRequest.cs)**: Định nghĩa dữ liệu gửi lên khi cập nhật một phần nhân viên; trường không gửi giữ nguyên, note gửi null để xóa.
- **[UpdateStaffShiftRequest.cs](../src/PetSpa.Modules/Operation/Endpoints/Requests/UpdateStaffShiftRequest.cs)**: Định nghĩa body của PATCH /api/staff-shifts/{id}: trường không gửi giữ nguyên giá trị.

### `Endpoints/Responses/`

- **[MyNotificationListResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/MyNotificationListResponse.cs)**: Định nghĩa một trang thông báo của nhân viên; UnreadCount tính trên mọi thông báo, NextCursor null khi hết dữ liệu.
- **[MyServiceSessionResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/MyServiceSessionResponse.cs)**: Định nghĩa dữ liệu trả về cho phiên dịch vụ có phân công còn hiệu lực của nhân viên.
- **[PagedStaffShiftResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/PagedStaffShiftResponse.cs)**: Định nghĩa dữ liệu trả về cho một trang ca làm và khóa để tải trang tiếp theo.
- **[RoomResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/RoomResponse.cs)**: Định nghĩa dữ liệu phòng dịch vụ trả về cho bên gọi.
- **[ServiceSessionGroupResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/ServiceSessionGroupResponse.cs)**: Định nghĩa dữ liệu trả về cho nhóm phiên bàn giao và dữ liệu phân trang của nhóm đang xử lý.
- **[ServiceSessionResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/ServiceSessionResponse.cs)**: Định nghĩa dữ liệu phiên dịch vụ trả về cho bên gọi.
- **[SessionCareResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/SessionCareResponse.cs)**: Định nghĩa thông tin chăm sóc chỉ đọc đi kèm phiên dịch vụ, dành cho nhân viên được giao và quầy.
- **[StaffAssignmentResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/StaffAssignmentResponse.cs)**: Định nghĩa dữ liệu phân công nhân viên trả về cho bên gọi.
- **[StaffNotificationResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/StaffNotificationResponse.cs)**: Định nghĩa dữ liệu thông báo nội bộ của nhân viên trả về cho bên gọi.
- **[StaffResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/StaffResponse.cs)**: Định nghĩa dữ liệu nhân viên trả về cho bên gọi.
- **[StaffShiftResponse.cs](../src/PetSpa.Modules/Operation/Endpoints/Responses/StaffShiftResponse.cs)**: Định nghĩa dữ liệu ca làm của nhân viên trả về cho bên gọi.

### `Endpoints/`

- **[RoomEndpoints.cs](../src/PetSpa.Modules/Operation/Endpoints/RoomEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho phòng dịch vụ.
  - `MapRoomEndpoints`: Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho phòng dịch vụ.
  - `GetRoomsAsync`: Đọc danh sách phòng dịch vụ.
  - `GetRoomAsync`: Đọc một phòng dịch vụ theo mã.
  - `CreateRoomAsync`: Chuyển yêu cầu HTTP đến nghiệp vụ tạo phòng dịch vụ; 201 kèm Location tới GET /api/rooms/{id}.
  - `UpdateRoomAsync`: Cập nhật một phần phòng dịch vụ; trường không gửi giữ nguyên.
  - `GetAvailableRoomsAsync`: Tra phòng trống tại thời điểm hiện tại hoặc trong khoảng giờ yêu cầu.
  - `GetUnavailableRoomsAsync`: Tra phòng không khả dụng tại thời điểm hiện tại hoặc trong khoảng giờ yêu cầu.
- **[ServiceSessionEndpoints.cs](../src/PetSpa.Modules/Operation/Endpoints/ServiceSessionEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho phiên dịch vụ.
  - `MapServiceSessionEndpoints`: Đăng ký các route phiên dịch vụ, phân công (OPS-07 -> OPS-07C) và bắt đầu thực hiện phiên (OPS-08).
  - `CreateGroupAsync`: Gửi kế hoạch phòng và khung giờ từng chi tiết để tạo nhóm phiên.
  - `GetCurrentAsync`: Đọc nhóm phiên dịch vụ đang được theo dõi theo trang.
  - `GetServiceSessionByIdAsync`: OPS-07C: Xem chi tiết phiên dịch vụ (kiểm tra quyền lễ tân/quản lý hoặc nhân viên còn phân công hiệu lực).
  - `UpdateServiceSessionAsync`: Cập nhật một phần phiên: phòng/giờ dự kiến (OPS-06A) hoặc trạng thái (OPS-08).
  - `ReportIncidentAsync`: Báo sự cố khiến phiên không thể thực hiện, kèm lý do.
  - `AssignStaffAsync`: OPS-07: Phân công nhân viên và tự động gửi thông báo lần đầu.
  - `ReassignStaffAsync`: OPS-07A: Đổi nhân viên phụ trách phân công và lưu lịch sử.
  - `RevokeAssignmentAsync`: OPS-07B: Hủy phân công mềm trên phiên WAITING.
  - `SendAssignmentReminderAsync`: OPS-07C: Gửi nhắc việc thủ công.
- **[StaffEndpoints.cs](../src/PetSpa.Modules/Operation/Endpoints/StaffEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho nhân viên.
  - `MapStaffEndpoints`: Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho nhân viên.
  - `GetStaffsAsync`: Đọc danh sách hồ sơ nhân viên theo quyền quản lý.
  - `GetStaffByIdAsync`: Đọc hồ sơ nhân viên theo mã.
  - `CreateStaffAsync`: Chuyển yêu cầu HTTP đến nghiệp vụ tạo nhân viên.
  - `UpdateStaffAsync`: Cập nhật một phần hồ sơ nhân viên; trường không gửi giữ nguyên.
  - `DeleteStaffAsync`: Yêu cầu chuyển sang không hoạt động cho nhân viên.
  - `GetAvailableStaffAsync`: Tra nhân viên có thể nhận việc theo khung giờ yêu cầu.
  - `GetUnAvailableStaffAsync`: Tra nhân viên đang bận theo khung giờ yêu cầu.
- **[StaffShiftEndpoints.cs](../src/PetSpa.Modules/Operation/Endpoints/StaffShiftEndpoints.cs)**: Đăng ký các tuyến HTTP và chính sách truy cập cho ca làm của nhân viên.
  - `MapStaffShiftEndpoints`: Gắn các tuyến HTTP theo nhóm và khai báo quyền truy cập cho ca làm của nhân viên.
  - `GetStaffShiftsAsync`: Đọc danh sách ca làm của nhân viên theo bộ lọc được gửi.
  - `CreateStaffShiftAsync`: Chuyển yêu cầu HTTP đến nghiệp vụ tạo ca làm của nhân viên.
  - `UpdateStaffShiftAsync`: Cập nhật một phần ca làm: lịch ca hoặc trạng thái.
  - `CancelStaffShiftAsync`: Yêu cầu hủy ca làm của nhân viên theo mã được gửi.

### `Infrastructure/Persistence/Configurations/`

- **[RoomConfiguration.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Configurations/RoomConfiguration.cs)**: Ánh xạ phòng dịch vụ sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho phòng dịch vụ.
- **[ServiceSessionConfiguration.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Configurations/ServiceSessionConfiguration.cs)**: Ánh xạ phiên dịch vụ sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho phiên dịch vụ.
- **[StaffAssignmentConfiguration.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Configurations/StaffAssignmentConfiguration.cs)**: Ánh xạ phân công nhân viên sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho phân công nhân viên.
- **[StaffConfiguration.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Configurations/StaffConfiguration.cs)**: Ánh xạ nhân viên sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho nhân viên.
- **[StaffNotificationConfiguration.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Configurations/StaffNotificationConfiguration.cs)**: Ánh xạ thông báo nội bộ của nhân viên sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột, khóa ngoại và chỉ mục cho thông báo nội bộ.
- **[StaffShiftConfiguration.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Configurations/StaffShiftConfiguration.cs)**: Ánh xạ ca làm của nhân viên sang bảng PostgreSQL và khai báo các ràng buộc dữ liệu.
  - `Configure`: Cấu hình bảng, cột và các ràng buộc cho ca làm của nhân viên.

### `Infrastructure/Persistence/`

- **[OperationDbContext.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/OperationDbContext.cs)**: Quản lý truy cập PostgreSQL và cấu hình mô hình dữ liệu của module vận hành.
  - `LockSessionAsync`: Khóa hàng trong giao dịch đang mở, giữ đến khi giao dịch kết thúc (D-28). Khóa trước, đọc dữ liệu sau. Mọi thao tác khóa theo cùng thứ tự phiên, phòng, nhân viên và theo mã tăng dần, để không chờ vòng tròn lẫn nhau.
  - `LockRoomAsync`: Khóa hàng phòng trong giao dịch đang mở (D-28).
  - `LockStaffAsync`: Khóa các hàng nhân viên theo mã tăng dần (D-28).
  - `OperationDbContext`: Khởi tạo DbContext với cấu hình được cung cấp.
  - `OnModelCreating`: Cấu hình mô hình dữ liệu của DbContext.

### `Infrastructure/Persistence/Repositories/`

- **[RoomRepository.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Repositories/RoomRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu phòng dịch vụ qua EF Core.
  - `GetPageAsync`: Đọc một trang phòng; đọc thêm một phòng để biết còn trang sau.
  - `GetByIdAsync`: Đọc một phòng theo mã.
  - `CreateAsync`: Tạo phòng ở trạng thái khả dụng và trả phòng vừa lưu; tên trùng trả Duplicate.
  - `UpdateAsync`: Cập nhật phòng trong một giao dịch và kiểm tra các phiên còn sử dụng phòng.
  - `TrySaveChangesAsync`: Lưu thay đổi; trả false khi tên phòng vi phạm unique index.
  - `DuplicateName`: Tạo kết quả lỗi trùng tên phòng.
  - `ToResponse`: Chuyển thực thể phòng sang dữ liệu trả về.
  - `GetAvailableAtAsync`: Đọc danh sách phòng trống tại thời điểm được chỉ định.
  - `GetUnAvailableAtAsync`: Đọc danh sách phòng không khả dụng tại thời điểm được chỉ định.
  - `GetAvailableAsync`: Đọc danh sách phòng trống trong khoảng giờ được chỉ định.
  - `GetUnAvailableAsync`: Đọc danh sách phòng không khả dụng trong khoảng giờ được chỉ định.
  - `QueryAvailabilityAtAsync`: Tạo truy vấn xác định các phòng có phiên hoạt động tại một thời điểm.
  - `QueryAvailabilityInRangeAsync`: Tạo truy vấn xác định các phòng có phiên giao với khoảng thời gian yêu cầu.
  - `QueryRoomsByOccupancyAsync`: Đọc các phòng khớp trạng thái và tình trạng có phiên sử dụng.
- **[ServiceSessionRepository.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Repositories/ServiceSessionRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu phiên dịch vụ qua EF Core.
  - `BeginWriteAsync`: Bắt đầu giao dịch cho thao tác thay đổi phiên dịch vụ.
  - `GetByBookingDetailIdsAsync`: Đọc các phiên của danh sách chi tiết lịch hẹn.
  - `GetOpenQueueSessionsAsync`: Đọc mã dòng và trạng thái của các phiên còn trong hàng chờ; dùng chỉ mục ix_service_session_open_queue (D-25).
  - `CloseQueueAsync`: Đánh dấu các phiên đã rời hẳn hàng chờ bằng một câu UPDATE; phiên đã đóng giữ mốc cũ. Không đổi updated_at vì đây là sổ sách của hàng chờ, không phải thay đổi của phiên.
  - `HasSessionsForDetailsAsync`: Kiểm tra có phiên nào đã được tạo cho các chi tiết lịch hẹn được chỉ định.
  - `HasRunningRoomSessionAsync`: Kiểm tra phòng đang có phiên thực hiện, có thể loại trừ một phiên.
  - `AddRange`: Đưa nhóm phiên dịch vụ mới vào danh sách chờ lưu.
  - `GetForUpdateAsync`: Khóa phiên rồi đọc kèm phòng và toàn bộ phân công (kèm thông tin nhân viên) để cập nhật hoặc bắt đầu phiên.
  - `GetByIdReadOnlyAsync`: Đọc chi tiết phiên dịch vụ không tracking để kiểm tra quyền truy cập và trả dữ liệu cho client.
  - `GetActiveAssignedSessionsByStaffIdAsync`: Truy vấn phiên gắn với phân công còn hiệu lực của nhân viên: phiên chưa xong, phiên hoàn tất và phiên dừng vì sự cố trong khoảng (OPS-11). Sự cố giữ phân công nên nhân viên vẫn thấy việc đã nhận (D-24).
  - `LockStaffAsync`: Khóa các nhân viên theo mã tăng dần.
  - `GetRoomForUpdateAsync`: Khóa phòng rồi đọc thông tin phòng (không tracking).
  - `HasOverlappingRoomSessionAsync`: Kiểm tra phòng có phiên hiệu lực nào khác giao khoảng [startUtc, endUtc) hay không.
  - `GetStaffIdsWithCoveringShiftAsync`: Trả về các staffId có ca làm SCHEDULED hoặc WORKING bao phủ trọn [startTime, endTime] trong ngày shiftDate.
  - `GetStaffIdsWithOverlappingAssignmentAsync`: Trả về các staffId đang có phân công còn hiệu lực trùng khoảng [startUtc, endUtc) trên phiên hiệu lực khác.
  - `SaveChangesAsync`: Lưu thay đổi phiên dịch vụ xuống cơ sở dữ liệu.
- **[StaffAssignmentRepository.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Repositories/StaffAssignmentRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu phân công nhân viên qua EF Core.
  - `GetSessionForUpdateAsync`: Khóa phiên rồi đọc kèm thông tin phòng và danh sách phân công (kèm nhân viên) để kiểm tra và cập nhật.
  - `GetStaffForUpdateAsync`: Khóa nhân viên rồi đọc hồ sơ (không tracking) để kiểm tra tồn tại và trạng thái hoạt động.
  - `HasCoveringShiftAsync`: Kiểm tra có ca làm SCHEDULED hoặc WORKING của nhân viên trong ngày shiftDate bao phủ trọn [startTime, endTime].
  - `HasOverlappingActiveAssignmentAsync`: Kiểm tra phân công hiệu lực khác của nhân viên có giao khoảng [startUtc, endUtc) trên phiên hiệu lực khác không.
  - `AddAsync`: Thêm bản ghi phân công mới vào DbContext.
  - `SaveChangesAsync`: Lưu thay đổi phân công xuống cơ sở dữ liệu.
  - `ExecuteInTransactionAsync`: Mở database transaction bảo đảm ghi phân công và thông báo nội bộ thành công/rollback nguyên tử.
- **[StaffNotificationRepository.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Repositories/StaffNotificationRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu thông báo nội bộ của nhân viên qua EF Core.
  - `GetByIdAsync`: Tìm bản ghi thông báo theo Id (có tracking phục vụ đánh dấu đã đọc).
  - `GetPageByStaffIdAsync`: Truy vấn một trang thông báo của nhân viên; mã tăng theo thời điểm tạo nên dùng làm khóa phân trang.
  - `CountUnreadAsync`: Đếm mọi thông báo chưa đọc của nhân viên.
  - `GetSessionWithAssignmentsAsync`: Đọc thông tin phiên kèm phòng và các phân công để kiểm tra quyền và xác định người nhận nhắc việc.
  - `AddAsync`: Thêm thông báo mới vào DbContext.
  - `SaveChangesAsync`: Ghi thay đổi thông báo xuống cơ sở dữ liệu.
- **[StaffRepository.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Repositories/StaffRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu nhân viên qua EF Core.
  - `BeginWriteAsync`: Mở giao dịch ghi cho hồ sơ nhân viên.
  - `GetForUpdateAsync`: Khóa hàng nhân viên rồi mới đọc (D-28), giữ khóa đến khi giao dịch kết thúc.
  - `CountPendingWorkAsync`: Đếm phân công còn hiệu lực trên phiên chưa xong, và ca đang làm hoặc đã lên lịch từ `today` trở đi.
  - `GetPageAsync`: Đọc một trang nhân viên theo mã tăng dần; đọc thêm một người để biết còn trang sau.
  - `GetByIdAsync`: Đọc nhân viên theo mã và trả kết quả tìm thấy.
  - `CreateAsync`: Tạo và lưu nhân viên.
  - `UpdateAsync`: Cập nhật dữ liệu được gửi cho nhân viên.
  - `DeleteAsync`: Chuyển nhân viên sang không hoạt động và cập nhật dấu quyền.
  - `UpdateAccess`: Đổi vai trò hoặc trạng thái và làm mới dấu quyền để vô hiệu hóa quyền cũ.
  - `GetAvailabilityAsync`: Tìm nhân viên bận theo phân công hoặc rảnh theo ca làm và phân công.
- **[StaffShiftRepository.cs](../src/PetSpa.Modules/Operation/Infrastructure/Persistence/Repositories/StaffShiftRepository.cs)**: Triển khai các thao tác truy vấn và ghi dữ liệu ca làm của nhân viên qua EF Core.
  - `BeginWriteAsync`: Bắt đầu giao dịch ghi.
  - `GetByStaffIdAsync`: Đọc các ca làm của một nhân viên.
  - `GetPageAsync`: Lọc ca làm rồi lấy một trang theo thứ tự ngày, giờ và mã ca.
  - `ProjectShifts`: Chọn ra các trường của ca làm để trả về.
  - `GetStaffForUpdateAsync`: Khóa nhân viên rồi đọc mã, tên và trạng thái phục vụ kiểm tra ca làm.
  - `HasOverlappingShiftAsync`: Kiểm tra ca còn hiệu lực của nhân viên có giao với khung giờ yêu cầu.
  - `GetForUpdateAsync`: Khóa nhân viên của ca rồi đọc ca kèm thông tin nhân viên. Khóa nhân viên (không khóa ca) vì việc xếp ca và phân công của một người đều kiểm tra lẫn nhau; ca không bao giờ đổi sang người khác.
  - `GetConflictingSessionIdsForShiftUpdateAsync`: Tìm các phiên đã phân công từng được ca cũ bao phủ nhưng sẽ nằm ngoài ca mới.
  - `HasActiveAssignedSessionsInWindowAsync`: Kiểm tra nhân viên có phân công còn hiệu lực trong khung giờ của ca.
  - `HasInProgressAssignedSessionsAsync`: Kiểm tra nhân viên còn phân công trên phiên đang thực hiện.
  - `AddAsync`: Đưa bản ghi mới vào danh sách chờ lưu.
  - `SaveChangesAsync`: Ghi các thay đổi đang được theo dõi xuống cơ sở dữ liệu.

### `Infrastructure/Services/`

- **[StaffAuthProfiles.cs](../src/PetSpa.Modules/Operation/Infrastructure/Services/StaffAuthProfiles.cs)**: Xử lý truy vấn hồ sơ nhân viên và quản trị viên để xác thực và kiểm tra quyền.
  - `GetStaffForAuthAsync`: Đọc hồ sơ xác thực tương ứng với mã nhân viên.
  - `GetActiveAdminIdsAsync`: Lấy danh sách mã quản trị viên đang hoạt động.

### `(gốc)`

- **[OperationModule.cs](../src/PetSpa.Modules/Operation/OperationModule.cs)**: Đăng ký cơ sở dữ liệu và các thành phần của module vận hành.
  - `AddOperationModule`: Đăng ký các dịch vụ của module vận hành.
  - `MapOperationModuleEndpoint`: Đăng ký các endpoint của module vận hành.

## Thư mục `tests/`


### `tests/PetSpa.ArchitectureTests/`

- **[ArchitectureRules.cs](../tests/PetSpa.ArchitectureTests/ArchitectureRules.cs)**: Ma trận phụ thuộc cho phép giữa các module (BR-GEN-01, BR-GEN-02): chỉ qua SharedKernel và Contracts.
- **[ArchitectureTests.cs](../tests/PetSpa.ArchitectureTests/ArchitectureTests.cs)**: Các test kiểm tra luật kiến trúc.
- **[EndpointAuthorization.cs](../tests/PetSpa.ArchitectureTests/EndpointAuthorization.cs)**: Bắt buộc tuyến HTTP khai báo quyền bằng chính sách có tên trong AuthorizationPolicies.
- **[LayerBoundaries.cs](../tests/PetSpa.ArchitectureTests/LayerBoundaries.cs)**: Luật phụ thuộc giữa các tầng trong module.
- **[RepositoryPaths.cs](../tests/PetSpa.ArchitectureTests/RepositoryPaths.cs)**: Tìm thư mục gốc repo (chứa PetSpa.slnx) và thư mục chứa assembly đã build của các module.

### `tests/PetSpa.ServerTests/`

- **[ApiAssert.cs](../tests/PetSpa.ServerTests/ApiAssert.cs)**: Các hàm kiểm tra và đọc JSON dùng chung cho kịch bản server.
- **[ApiContractTests.cs](../tests/PetSpa.ServerTests/ApiContractTests.cs)**: Hợp đồng API không cần PostgreSQL: openapi.yaml khớp các tuyến, hạn mức đăng nhập theo IP sau proxy, định dạng lỗi và log.
- **[ApiClient.cs](../tests/PetSpa.ServerTests/ApiClient.cs)**: Gửi request HTTP tới API đang chạy trên Kestrel và đọc phản hồi; dùng chung cho mọi bước kịch bản.
- **[ConcurrencyTests.cs](../tests/PetSpa.ServerTests/ConcurrencyTests.cs)**: Hai yêu cầu ghi chồng lên nhau: yêu cầu đến sau phải thấy kết quả của yêu cầu trước (D-28). Mỗi test tự tạo dữ liệu riêng nên chạy theo thứ tự nào cũng được, sau kịch bản chính.
- **[DatabaseFixture.cs](../tests/PetSpa.ServerTests/DatabaseFixture.cs)**: Áp dụng migration của sáu module và ghi tài khoản nhân viên mẫu; chạy một lần cho mỗi lần chạy test.
- **[ErrorHandlingTests.cs](../tests/PetSpa.ServerTests/ErrorHandlingTests.cs)**: Chỉ lỗi kết nối hoặc lỗi PostgreSQL tạm thời mới trả 503; lỗi ràng buộc dữ liệu trả 409/400. Không cần database.
- **[ScenarioState.cs](../tests/PetSpa.ServerTests/ScenarioState.cs)**: Dữ liệu một bước tạo ra để các bước sau dùng: token, mã khách, danh mục, booking, phiên và hóa đơn.
- **[ServerFixture.cs](../tests/PetSpa.ServerTests/ServerFixture.cs)**: Khởi động API một lần cho cả lần chạy: áp dụng migration, ghi dữ liệu mẫu, mở HttpClient và kết nối PostgreSQL.
- **[ServerScenarioTests.Auth.cs](../tests/PetSpa.ServerTests/ServerScenarioTests.Auth.cs)**: Use case Auth: phân quyền tuyến, health, đăng nhập, sự cố PostgreSQL, bảo vệ quản trị viên cuối cùng, đăng xuất và khóa tạm.
- **[ServerScenarioTests.Billing.cs](../tests/PetSpa.ServerTests/ServerScenarioTests.Billing.cs)**: Use case Billing: lập hóa đơn (BILL-01), giảm giá (BILL-02), thu tiền (BILL-03) và tra cứu hóa đơn (BILL-04).
- **[ServerScenarioTests.Bookings.cs](../tests/PetSpa.ServerTests/ServerScenarioTests.Bookings.cs)**: Use case Booking: kiểm tra request, tạo lịch, giữ giá, chuyển trạng thái, ràng buộc PostgreSQL, bàn giao trong transaction
- **[ServerScenarioTests.Catalog.cs](../tests/PetSpa.ServerTests/ServerScenarioTests.Catalog.cs)**: Use case Catalog (Resource): danh mục, dịch vụ, tùy chọn, tìm kiếm và ngừng kinh doanh mà vẫn giữ lịch sử.
- **[ServerScenarioTests.Customers.cs](../tests/PetSpa.ServerTests/ServerScenarioTests.Customers.cs)**: Use case Customer và Pet: lỗi ProblemDetails, kích hoạt tài khoản khách, hồ sơ, thú cưng, quyền sở hữu và ngừng hoạt động.
- **[ServerScenarioTests.Operations.cs](../tests/PetSpa.ServerTests/ServerScenarioTests.Operations.cs)**: Use case Operation: phòng, nhân viên, ca làm, bàn giao phiên dịch vụ, phân công, thông báo, hỏi lại thông báo
- **[ServerScenarioTests.cs](../tests/PetSpa.ServerTests/ServerScenarioTests.cs)**: Kịch bản API đầy đủ chạy trên PostgreSQL thật, từ đăng nhập, khách, danh mục, booking, vận hành đến hóa đơn (E2E-01).
- **[StepOrderer.cs](../tests/PetSpa.ServerTests/StepOrderer.cs)**: Thứ tự chạy của một bước kịch bản; các bước sau dùng dữ liệu do bước trước tạo.

### `tests/PetSpa.UnitTests/`

- **[ActorIdentityTests.cs](../tests/PetSpa.UnitTests/ActorIdentityTests.cs)**: Mã tài khoản dùng để ghi người thực hiện (D-11).
- **[AuthTests.cs](../tests/PetSpa.UnitTests/AuthTests.cs)**: Số điện thoại đăng nhập và mã kích hoạt tài khoản khách.
- **[BillingTests.cs](../tests/PetSpa.UnitTests/BillingTests.cs)**: Chọn hóa đơn còn hiệu lực của booking (BR-BILL-01).
- **[BookingBillableTests.cs](../tests/PetSpa.UnitTests/BookingBillableTests.cs)**: Dữ liệu tính tiền Booking cấp cho Billing (BILL-01, D-24): chỉ dịch vụ COMPLETED, theo giá đã chốt lúc đặt.
- **[BookingHandoffTests.cs](../tests/PetSpa.UnitTests/BookingHandoffTests.cs)**: Tập dòng bàn giao phải đúng và đủ các dòng còn hiệu lực (BR-OPS-04, BR-BOOK-05).
- **[BusinessTimeTests.cs](../tests/PetSpa.UnitTests/BusinessTimeTests.cs)**: Ca làm theo giờ Việt Nam phải khớp với mốc UTC của phiên (D-12).
- **[CurrentSessionGroupTests.cs](../tests/PetSpa.UnitTests/CurrentSessionGroupTests.cs)**: Cờ chốt lịch và lập hóa đơn của nhóm phiên hiện tại (OPS-21, D-24).
- **[CurrentSessionQueueTests.cs](../tests/PetSpa.UnitTests/CurrentSessionQueueTests.cs)**: Hàng chờ của quầy (OPS-21, D-25): nhóm nào hiện, nhóm nào tạm ẩn, nhóm nào rời hẳn
- **[CustomerValidationTests.cs](../tests/PetSpa.UnitTests/CustomerValidationTests.cs)**: Quy tắc dữ liệu khi tạo hồ sơ khách hàng (BR-CUS-01..03).
- **[OperationRoomTests.cs](../tests/PetSpa.UnitTests/OperationRoomTests.cs)**: Tên và loại phòng bắt buộc, được bỏ khoảng trắng đầu cuối và không vượt độ dài cột (OPS-01).
- **[OperationShiftTests.cs](../tests/PetSpa.UnitTests/OperationShiftTests.cs)**: Ca làm thuộc một ngày và giờ kết thúc sau giờ bắt đầu (BR-OPS-03).
- **[PersonalDateWindowTests.cs](../tests/PetSpa.UnitTests/PersonalDateWindowTests.cs)**: Khoảng ngày của các danh sách cá nhân /api/me (D-18).
- **[ResourceValidationTests.cs](../tests/PetSpa.UnitTests/ResourceValidationTests.cs)**: Quy tắc dữ liệu của danh mục, dịch vụ và tùy chọn dịch vụ (BR-RES-01..04).
- **[ServiceIncidentTests.cs](../tests/PetSpa.UnitTests/ServiceIncidentTests.cs)**: Báo sự cố dừng phiên (OPS-13 mới, D-24): quyền, lý do, trạng thái và giao dịch chung với Booking.
- **[ServiceSuggestionTests.cs](../tests/PetSpa.UnitTests/ServiceSuggestionTests.cs)**: Gợi ý dịch vụ bằng Gemini (D-27): lọc kết quả của mô hình, đọc phản hồi và xử lý lỗi. Không gọi Gemini thật.
- **[SharedKernelHttpTests.cs](../tests/PetSpa.UnitTests/SharedKernelHttpTests.cs)**: Kết quả nghiệp vụ được trả về theo một định dạng ProblemDetails với "code" ổn định.
- **[StaffValidationTests.cs](../tests/PetSpa.UnitTests/StaffValidationTests.cs)**: Quy tắc dữ liệu hồ sơ nhân viên (BR-OPS-16) và nội dung thông báo theo giờ Việt Nam (D-12).

Trong test, mỗi hàm là một ca kiểm thử và tên hàm mô tả tình huống được kiểm tra, nên không liệt kê ở đây. Cách chạy:

```powershell
./tests/run-tests.ps1 -Quick
```

Chi tiết ở [tests/README.md](../tests/README.md).
