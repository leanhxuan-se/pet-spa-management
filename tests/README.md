# Kiểm thử PetSpa

## Chạy cục bộ

Cần .NET 10 SDK và PowerShell. Bộ test dùng xUnit v3 trên Microsoft.Testing.Platform; `global.json` ở thư mục gốc bật chế độ này cho `dotnet test`. Cấu hình chung của các project test nằm trong `tests/Directory.Build.props`.

Từ thư mục gốc, chạy chế độ nhanh để build solution và chạy Unit Test cùng Architecture Test. Chế độ này không cần PostgreSQL.

```powershell
./tests/run-tests.ps1 -Quick
```

Để chạy cả kiểm thử server, dùng một database PostgreSQL thử nghiệm trống. Bộ test áp dụng migration của cả sáu module và ghi dữ liệu mẫu. Có thể dùng PostgreSQL sẵn có hoặc khởi động container dùng một lần.

```powershell
docker run --rm -d --name petspa-test-postgres -p 127.0.0.1:55432:5432 -e POSTGRES_USER=petspa_test -e POSTGRES_PASSWORD=petspa_test -e POSTGRES_DB=petspa_test postgres:17
docker exec petspa-test-postgres pg_isready -h 127.0.0.1 -U petspa_test -d petspa_test
```

Khi PostgreSQL báo `accepting connections`, chạy các lệnh sau.

```powershell
$env:PETSPA_TEST_CONNECTION = 'Host=127.0.0.1;Port=55432;Database=petspa_test;Username=petspa_test;Password=petspa_test'
./tests/run-tests.ps1
```

Thêm `-Coverage` để ghi báo cáo độ bao phủ Cobertura vào `TestResults/` (đã được Git bỏ qua).

```powershell
./tests/run-tests.ps1 -Coverage
```

Có thể chạy từng project bằng `dotnet test --project tests/PetSpa.UnitTests`, hoặc cả solution bằng `dotnet test --solution PetSpa.slnx`. Khi chưa đặt `PETSPA_TEST_CONNECTION`, test server được đánh dấu skipped; `run-tests.ps1` ở chế độ đầy đủ coi skipped là lỗi.

Sau khi chạy, dùng `docker stop petspa-test-postgres` để xóa container và dữ liệu thử nghiệm. Tạo lại container hoặc dùng database trống khác cho lần chạy đầy đủ tiếp theo.

## Dữ liệu mẫu để thử API thủ công

1. [Áp dụng migration của cả sáu module](../README.md#khởi-tạo-cơ-sở-dữ-liệu) trên database thử nghiệm mà API sử dụng.
2. Chạy toàn bộ [seed-test-data.sql](sql/seed-test-data.sql) trong trình soạn thảo SQL của PostgreSQL hoặc Supabase. Nếu dùng `psql`, chạy lệnh sau từ thư mục gốc, thay thông tin kết nối bằng database thử nghiệm của bạn.

   ```powershell
   $env:PGCLIENTENCODING = 'UTF8'
   psql -h 127.0.0.1 -p 5432 -U postgres -d petspa_dev -v ON_ERROR_STOP=1 -f tests/sql/seed-test-data.sql
   ```

3. Khởi động API và dùng `POST /api/auth/login` ở Swagger với một số điện thoại dưới đây và mật khẩu chung `PetSpa-Test-only!2026`. Dùng token trả về để gọi các endpoint có phân quyền.

| Số điện thoại | Hồ sơ |
| --- | --- |
| `0900990101` | Quản trị viên |
| `0900990102` | Quản lý |
| `0900990103` | Lễ tân |
| `0900990104` | Nhân viên đã có ca, phân công và thông báo |
| `0900990201`, `0900990202` | Hai khách hàng có lịch riêng để thử quyền sở hữu |
| `0900990105`, `0900990203` | Hồ sơ để thử cấp tài khoản nhân viên và kích hoạt tài khoản khách |

Kết quả cuối của script trả về ID để gọi API. Dùng tài khoản lễ tân để xem `GET /api/bookings` và `GET /api/service-sessions/current`. Nhóm **Chờ lập hóa đơn** xuất hiện trong danh sách phiên hiện tại. Lịch **Đã có hóa đơn** có hóa đơn còn hiệu lực nên API lọc khỏi danh sách. Dùng tài khoản nhân viên để xem `GET /api/me/service-sessions` và `GET /api/me/notifications`. Dùng mã lịch hoặc mã hóa đơn để tra cứu qua `GET /api/invoices`.

Script tạo lịch tương đối theo thời điểm chạy. Nếu đã nạp bản trước, chạy lại để bổ sung danh mục Resource. Hai danh mục mốc `[TEST] Chăm sóc thú cưng` và `[TEST] Chăm sóc thú cưng nhỏ` giúp giữ các thay đổi đã thực hiện qua API ở các lần chạy sau. Dùng database thử nghiệm riêng cho bộ test tự động vì `PetSpa.ServerTests` cần database chưa có schema PetSpa. [Chi tiết bộ dữ liệu mẫu](sql/seed-test-data.md)

## Phạm vi

| Hạng mục | Ưu tiên | Ca kiểm tra |
| --- | --- | --- |
| Unit Test | P0 | Chạy quy tắc độc lập của từng module. |
| Integration Test | P0 | Kiểm tra contract hoặc repository thật của từng module với PostgreSQL. |
| API Test | P0 | Gửi HTTP qua Kestrel để kiểm tra request, status và payload của từng module. |
| Architecture Test | P0 | Kiểm tra tham chiếu giữa module và phụ thuộc giữa các layer của từng module. |
| Authentication & Authorization Test | P0 | Kích hoạt đúng hồ sơ, mật khẩu sai, quyền sở hữu, bảo vệ quản trị viên cuối cùng và thu hồi token của hai phiên đăng nhập. |
| Database Test | P0 | Áp dụng migration của sáu module và kiểm chứng PostgreSQL từ chối số đăng nhập trùng, chi tiết lịch mồ côi và đơn giá âm. |
| Concurrency Test | P0 | Hai lần đăng ký cùng tài khoản gửi cùng lúc chỉ tạo một tài khoản nhờ ràng buộc unique của PostgreSQL. `ConcurrencyTests` giữ khóa PostgreSQL để hai request chắc chắn chồng nhau, rồi kiểm tra thu tiền, giảm giá, bàn giao, hủy lịch, ca, phân công, phòng và admin cuối cùng (D-28). |
| End-to-End Test | P0 | Tạo và tiếp nhận lịch, bàn giao phiên, phân công, thực hiện dịch vụ, chốt booking, lập hóa đơn và ghi nhận thu tiền. |

`PetSpa.UnitTests` chia theo module thành các lớp test xUnit (`AuthTests`, `CustomerValidationTests`, `ResourceValidationTests`, `BookingHandoffTests`, `SharedKernelHttpTests`...). `PetSpa.ArchitectureTests` tách mỗi luật thành một test riêng. Hai project này chạy độc lập. `PetSpa.ServerTests` chạy sáu hạng mục còn lại qua Kestrel, JWT và PostgreSQL thật, với cùng điểm cấu hình API và middleware như ứng dụng. Kho khóa Data Protection dùng bộ nhớ để cô lập lần chạy.

### Cấu trúc `PetSpa.ServerTests`

| Tệp | Nội dung |
| --- | --- |
| `ServerFixture.cs` | Collection fixture `ServerFixture` chạy một lần cho cả lần chạy. Nó áp dụng migration của sáu module, ghi tài khoản nhân viên mẫu (`DatabaseFixture.cs`), khởi động API và giữ dữ liệu dùng chung giữa các bước trong `ScenarioState`. Fixture cũng cung cấp hàm chạy truy vấn SQL để kiểm tra dữ liệu đã ghi. |
| `ApiClient.cs`, `ApiAssert.cs` | Hàm HTTP dùng chung (`SendAsync`, `ExpectAsync`, `LoginAsync`) và hàm kiểm tra JSON (`Require`, `RequireProblem`, `Id`, `ContainsId`, `Detail`, `Range`). |
| `ServerScenarioTests.cs` | Khai báo lớp test, hằng số và hàm chuyển tiếp tới fixture. Mỗi request và câu lệnh SQL nhận `TestContext.Current.CancellationToken` của bước đang chạy. |
| `ServerScenarioTests.Auth.cs` | Phân quyền tuyến, health, đăng nhập, sự cố PostgreSQL, bảo vệ quản trị viên cuối cùng, đăng xuất và khóa tạm. |
| `ServerScenarioTests.Customers.cs` | Lỗi ProblemDetails, kích hoạt tài khoản khách, hồ sơ, thú cưng, quyền sở hữu và ngừng hoạt động khách. |
| `ServerScenarioTests.Catalog.cs` | Danh mục, dịch vụ, tùy chọn, tìm kiếm và ngừng kinh doanh. |
| `ServerScenarioTests.Bookings.cs` | Kiểm tra request, tạo lịch, giữ giá, chuyển trạng thái, ràng buộc PostgreSQL, bàn giao trong transaction của bên gọi, sửa, tìm, phân trang và hủy lịch. |
| `ServerScenarioTests.Operations.cs` | Phòng, nhân viên, ca làm, bàn giao phiên, phân công, thông báo, hỏi lại thông báo, lịch trống và hoàn tất phiên. |
| `ServerScenarioTests.Billing.cs` | BILL-01 đến BILL-04 và E2E-01. |
| `ApiContractTests.cs` | Kiểm tra không cần PostgreSQL: `openapi.yaml` khớp với các tuyến trong code, mỗi IP sau proxy có hạn mức đăng nhập riêng, log không chứa query string. |
| `ConcurrencyTests.cs` | Hai request ghi chồng lên nhau (D-28). Mỗi test tự tạo dữ liệu nên chạy riêng được, không nằm trong chuỗi bước. |

Mỗi bước là một test riêng có `[Step(n)]`. `StepOrderer` chạy các bước theo số thứ tự vì bước sau dùng dữ liệu bước trước tạo, như mã khách, booking, phiên và hóa đơn. Hầu hết use case chạy liền nhau. Ba bước chạy sau phần Billing như kịch bản gốc. Bước sửa và hủy lịch cần phòng do Operation tạo. Bước ngừng hoạt động khách cần booking mẫu. Bước đăng xuất thu hồi token khách mà các bước trước dùng. Nếu một bước thất bại, các bước sau báo lỗi ngay và ghi tên bước đó thay vì chạy trên dữ liệu thiếu. Collection tắt chạy song song vì các bước dùng chung một database. Mỗi bước vẫn in các dòng `PASS ...` như trước, và `[assembly: CaptureConsole]` đưa chúng vào kết quả test.

### Bao phủ P0 theo module

| Module | Unit | Integration với PostgreSQL | API qua HTTP |
| --- | --- | --- | --- |
| Auth | Mã kích hoạt gắn với mã khách và số điện thoại | Guard xác thực đối chiếu tài khoản còn hiệu lực với hồ sơ nhân viên | Đăng nhập, mã lỗi khi sai mật khẩu hoặc gửi trường dư, kích hoạt và thu hồi phiên |
| Billing | Quy tắc chọn hóa đơn còn hiệu lực | Unique index, giao dịch hóa đơn, rollback liên module và lọc hàng chờ Operation | Lập hóa đơn, giảm giá, ghi nhận tiền mặt hoặc chuyển khoản, tra cứu và phân trang |
| Booking | Tập chi tiết bàn giao đầy đủ và nhất quán, tiến độ dòng chỉ đi tới, chỉ dòng COMPLETED được tính tiền | Contract bàn giao tham gia và hoàn tác cùng giao dịch bên gọi | Tạo lịch, kiểm tra quyền và dữ liệu, giữ giá và đổi trạng thái |
| Customer | Xác thực dữ liệu hồ sơ mới | Contract Booking trả đúng cặp khách–thú cưng và từ chối chủ sai | Tạo, đọc hồ sơ và thú cưng, kiểm tra dữ liệu sai và quyền sở hữu |
| Operation | Ngày làm việc và khoảng giờ của ca, quyền và giao dịch khi báo sự cố, cờ chốt lịch và lập hóa đơn của nhóm phiên, giữ hoặc đóng nhóm trong hàng chờ quầy với số lần gọi module cố định | Repository phân biệt ca chồng lấn với ca tiếp giáp | Tạo ca, bàn giao, kiểm tra quyền và khoảng giờ phòng/nhân viên |
| Resource | Tên, trạng thái và mã cấp cha trong danh mục | Contract lọc tùy chọn theo trạng thái danh mục và vẫn đọc mô tả lịch cũ | Đọc danh mục công khai, kiểm tra quyền ghi và dữ liệu không hợp lệ |

### Luồng trong sơ đồ

| Luồng | Ca kiểm tra qua HTTP |
| --- | --- |
| AUTH-01, CUS-01–06 | Đăng nhập hợp nhất, kích hoạt tài khoản mới, quyền sở hữu, thêm, sửa và vô hiệu hóa hồ sơ. |
| RES-01–02, BOOK-01–07 | Quản lý và lọc danh mục, giữ đơn giá lúc đặt, đổi dịch vụ, sửa lịch, hủy, chốt, tìm và phân trang. |
| OPS-01–22 | Phòng, nhân viên, ca làm, khả dụng, bàn giao phiên, phân công, thông báo, thực hiện dịch vụ và theo dõi nhóm. Ca OPS-19 báo chênh lệch nếu tài khoản STAFF ghi được ghi chú chăm sóc. |
| BILL-01 | Dòng hoàn thành theo giá đã lưu, snapshot sau khi đổi danh mục, từ chối lịch thiếu dữ liệu, một hóa đơn hiệu lực khi gửi lại yêu cầu tạo, tạo lại sau khi hóa đơn cũ bị hủy. |
| BILL-02 | Quyền lễ tân và quản lý, biên số tiền, tổng sau giảm, gọi lại và hóa đơn đã đóng. |
| BILL-03 | Ghi tiền mặt và chuyển khoản, xác thực số tiền, gửi lại khi hóa đơn đã PAID, mã giao dịch trùng, rollback khi Booking từ chối hoặc lỗi tạm thời, rồi thử lại. |
| BILL-04 | Quyền tra cứu, bộ lọc thời gian/trạng thái/booking, phân trang, kết quả rỗng và chi tiết có dữ liệu in. |
| E2E-01 | Từ tiếp nhận lịch và phân công nhân viên đến biên nhận với hóa đơn PAID và lịch giữ COMPLETED. |

Ở ranh giới module, Booking dùng `Contracts` của Customer và Resource. Billing dùng `Contracts` của Booking và Resource. Operation dùng `Contracts` của Booking, Billing và Resource. Các module dùng SharedKernel, còn SharedKernel đứng độc lập. Hai enum `BookingStatus` và `BookingDetailStatus` là ngoại lệ cho Operation vì xuất hiện trong chữ ký contract Booking.

Architecture quét project, assembly và mã nguồn của từng module. Nó cũng bắt buộc mọi route khai báo quyền bằng chính sách có tên trong `AuthorizationPolicies`. Ở ranh giới layer, Domain đứng độc lập với các layer ngoài và framework web hoặc lưu trữ. Endpoints truy cập nghiệp vụ qua Application. Application và Infrastructure chỉ dùng DTO của Endpoints. Bộ test ghi cụ thể những phụ thuộc cũ ở Application và Contracts để vẫn phát hiện việc thêm phụ thuộc sai vào tệp khác hoặc namespace mới.
