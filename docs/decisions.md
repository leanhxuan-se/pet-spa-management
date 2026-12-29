# Các quyết định lệch so với thiết kế gốc

Thiết kế gốc là ERD, Quy tắc nghiệp vụ và Use Case bản 3.0 (19/11/2026), chỉ lưu cục bộ. Các tệp bản 4.0 trong `docs/Base/` mô tả hệ thống đang chạy, đã tính các quyết định dưới đây. Tài liệu này ghi các điểm code **cố ý** làm khác thiết kế đó, để người đọc không coi chúng là lỗi. Mỗi mục nêu thiết kế gốc, cách làm hiện tại và lý do.

## D-01. Auth có kho tài khoản riêng

- **Thiết kế gốc:** Auth đọc thông tin đăng nhập trực tiếp từ `customer.customer.password_hash` và `operation.staff.password_hash` (ERD mục 1, BR-AUTH-01).
- **Hiện tại:** Auth sở hữu bảng `petspa_auth.accounts`. Mỗi dòng gắn với đúng một hồ sơ, `customer_id` hoặc `staff_id`, được kiểm tra bằng CHECK `ck_accounts_profile`. Bảng lưu `login_phone`, `password_hash`, `is_enabled`, `token_version` và `last_login_at`. Customer và Operation chỉ cung cấp thông tin hồ sơ cho Auth qua `ICustomerAuthProfiles` và `IStaffAuthProfiles`.
- **Lý do:** dữ liệu xác thực có đúng một module sở hữu (BR-GEN-01). Bật hoặc tắt tài khoản tách khỏi trạng thái hồ sơ. Có chỗ lưu phiên bản token để thu hồi.

## D-02. Một API đăng nhập chung

- **Thiết kế gốc:** khách đăng nhập qua `POST /api/auth/customer/login`, nhân sự qua `POST /api/auth/staff/login` (BR-AUTH-04).
- **Hiện tại:** cả hai dùng `POST /api/auth/login` với `phone` và `password`. Phản hồi vẫn giữ đúng BR-AUTH-05: `accessToken`, `tokenType`, `expiresAtUtc`, `role` và `user` (`id`, `fullName`, `phone`). Client định tuyến màn hình theo `role`.
- **Lý do:** số điện thoại đăng nhập là duy nhất trong `petspa_auth.accounts`, nên không cần client chọn loại tài khoản trước.

## D-03. Khách tự kích hoạt tài khoản bằng mã

- **Thiết kế gốc:** quầy nhập mật khẩu cho khách khi tạo hồ sơ (CUS-03, BR-CUS-01).
- **Hiện tại:** quầy tạo hồ sơ khách rồi cấp mã kích hoạt qua `POST /api/auth/customers/{customerId}/activation`. Mã có hiệu lực 15 phút và gắn với mã khách và số điện thoại. Khách tự đặt mật khẩu qua `POST /api/auth/register`. Tài khoản nhân sự do quản lý hoặc admin tạo qua `POST /api/auth/staff-accounts`.
- **Lý do:** nhân viên quầy không cần biết mật khẩu của khách.

## D-04. Đăng xuất thu hồi token

- **Thiết kế gốc:** chỉ dùng access token có thời hạn, không có đăng xuất phía server (BR-AUTH-06).
- **Hiện tại:** `POST /api/auth/logout` tăng `token_version`. Mỗi request đều so token với `token_version` và `AccessStamp` của hồ sơ, nên token cũ hết hiệu lực ngay khi đăng xuất, đổi mật khẩu, khóa tài khoản hoặc hồ sơ chuyển INACTIVE.
- **Lý do:** không phải chờ token hết hạn mới chặn được tài khoản bị vô hiệu hóa.
- **Đánh đổi:** mỗi request có thêm một truy vấn kiểm tra. Khi database không phản hồi, API trả 503.

## D-05. Schema Auth tên `petspa_auth`

- **Thiết kế gốc:** chỉ có 5 schema nghiệp vụ, Auth không có bảng riêng.
- **Hiện tại:** schema thứ sáu tên `petspa_auth`, có tiền tố để không trùng schema `auth` mà Supabase dùng sẵn.

## D-06. Phạm vi của admin và cách khai báo quyền

- **Thiết kế gốc:** admin là vai trò quản trị hệ thống, nằm ngoài bảng Use Case nghiệp vụ, chỉ dùng các API mà policy cho phép (BR-AUTH-03, UseCase 1.1). Thiết kế không nói rõ admin được vào API nào.
- **Hiện tại:** admin dùng chính sách `ManagerOrAdmin`, gồm quản lý nhân viên, ca làm và tài khoản nhân viên, cùng với manager. Admin không dùng nghiệp vụ quầy: khách hàng, booking, phiên dịch vụ, phân công, hóa đơn, phòng và ghi danh mục đều trả 403 cho admin. Trước đây admin bị chặn ở booking và hóa đơn nhưng lại điều phối được phòng và phiên; nay hai tầng đã thống nhất.
- **Cách khai báo:** mọi route dùng một chính sách có tên trong `AuthorizationPolicies`. Không dùng `RequireAuthorization()` rỗng, `RequireRole` hay lambda. Mỗi chính sách gọi đúng helper trong `ClaimsPrincipalExtensions` mà service dùng, nên route và service không lệch nhau. Architecture test và ServerTests chặn việc thêm route vi phạm.
- **Áp dụng nghiệp vụ:** ghi phòng chỉ cho manager (OPS-01). Ghi `specialNote` ban đầu chỉ cho receptionist (BR-CUS-08, BR-OPS-11); D-22 mở thêm cho manager.

## D-07. Phân trang bằng cursor theo vị trí

- **Thiết kế gốc:** BOOK-07 và OPS-03 dùng `nextCursor`; các danh sách khác (khách hàng, nhân viên, phòng, danh mục) không nói cách phân trang.
- **Hiện tại:** `GET /api/customers`, `/api/staff`, `/api/rooms`, `/api/categories`, `/api/services` và `/api/categories/{categoryId}/services` trả `{ items, nextCursor }`, nhận `cursor` và `pageSize` (1–100, mặc định 50). Cursor là chuỗi mờ mã hóa vị trí, nên giữ được thứ tự theo tên của danh mục và dịch vụ. `GET /api/services/{serviceId}/options` và danh sách thú cưng của một khách vẫn trả mảng vì luôn nhỏ.
- **Đánh đổi:** cursor theo vị trí có thể lặp hoặc bỏ sót một phần tử nếu có bản ghi được thêm hoặc xóa giữa hai lần tải trang. Booking và hóa đơn vẫn dùng keyset cursor riêng vì cần thứ tự ổn định cho màn hình quầy.

## D-08. Khóa tạm khi đăng nhập sai

- **Thiết kế gốc:** BR-AUTH-01 chỉ yêu cầu tài khoản ACTIVE và mật khẩu đúng.
- **Hiện tại:** 5 lần sai liên tiếp thì tài khoản bị chặn đăng nhập mới trong 15 phút (`failed_login_count`, `locked_until_utc`). API vẫn trả 401 như sai mật khẩu để không lộ tài khoản có tồn tại hay không. Đăng nhập đúng, đặt lại mật khẩu hoặc bật lại tài khoản thì đếm lại từ 0.
- **Lý do giữ phiên đang dùng:** khóa không thu hồi token hiện có, để người cố đoán mật khẩu không đá được chủ tài khoản ra khỏi phiên đang làm việc. Muốn thu hồi phiên thì quản lý tắt tài khoản.

## D-09. Thay đổi hợp đồng API cho client (giai đoạn 5)

- `PUT /api/customers/{id}` và `PUT /api/pets/{id}` (nay là `PATCH`, xem D-10) trả 200 thay vì 201. Danh sách khách rỗng trả 200 thay vì 404.
- Trường JSON đổi tên: `customersId` thành `customerId` (tạo và đọc thú cưng), `avtURL` thành `avatarUrl` (khách hàng). Cột database giữ nguyên.
- Route mới `/api/rooms` và `PATCH /api/bookings/{id}`. Route cũ `/api/room` và `PATCH /api/booking/{id}` từng chạy song song với header `Deprecation`; nay đã gỡ, gọi route cũ trả 404.
- Sáu danh sách ở D-07 đổi từ mảng sang trang.
- Enum `Species` và `Gender` dùng chung ở SharedKernel. Giá trị JSON không đổi.

## D-10. Chuẩn hóa API cập nhật (PATCH) và route lồng của Resource

- **Quy tắc chung:** mọi thao tác cập nhật dùng `PATCH` và cập nhật một phần: trường có trong body thì sửa, trường không gửi giữ nguyên. Chỉ các trường tùy chọn sau nhận `null` để xóa: `description` của danh mục và dịch vụ, `minWeight`/`maxWeight` của tùy chọn dịch vụ, `email` của khách hàng, `note` của nhân viên, `note` của lịch hẹn và `specialNote` của thú cưng; ở các trường khác `null` được coi như không gửi. Body rỗng trả 400. ID của tài nguyên đang sửa nằm trên URL; ID khóa ngoại (`categoryId` của dịch vụ, `roomId` của phiên, `staffId` khi phân công) vẫn ở body. Với route lồng, ID cha lấy từ URL nên không gửi trong body (gửi thừa trả 400).
- **Gộp theo tài nguyên chính:**
  - `PATCH /api/bookings/{id}` nhận `bookingTime`, `contactName`, `contactPhone`, `note`, `serviceOptionIds`, `status` (`confirmed`, `completed`). Các phần chạy theo thứ tự thông tin → dịch vụ → trạng thái trong một giao dịch; một phần lỗi thì không lưu phần nào. Thay cho `PUT /api/bookings/{id}` và `PUT /api/bookings/{id}/services`.
  - `PATCH /api/staff-shifts/{id}` nhận `shiftDate`, `startTime`, `endTime` (quản lý, admin) hoặc `status` (`WORKING` vào ca, `COMPLETED` kết thúc ca). Thay cho `PUT` và `POST .../start`, `.../finish`.
  - `PATCH /api/service-sessions/{id}` nhận `roomId`, `expectedStartAt`, `expectedFinishAt` (lễ tân, quản lý) hoặc `status` (`IN_PROGRESS`, `COMPLETED`; nhân viên được phân công). Thay cho `PUT` và `POST .../start`, `.../complete`.
  - Ca làm và phiên không nhận lịch/phòng cùng `status` trong một request (400), vì hai nhóm trường do hai vai trò khác nhau thực hiện. Route mở cho mọi tài khoản nhân sự (`StaffOnly`); service kiểm tra quyền theo nhóm trường như trước. Hủy vẫn dùng `DELETE`.
  - `PATCH /api/pets/{id}` nhận cả `specialNote` (lễ tân, quản lý; D-22), thay cho `PUT /api/pets/{id}/special-note`.
  - `PATCH /api/invoices/{id}` với `discountAmount` thay cho `PUT /api/invoices/{id}/discount`.
- **Tài nguyên con:** `PATCH /api/service-sessions/{id}/assignments/{assignmentId}` (thay người), `PATCH /api/me/notifications/{id}` với `{ "isRead": true }` (thay `PUT .../read`, vẫn trả 204).
- **Resource:** dịch vụ tạo và liệt kê qua `/api/categories/{categoryId}/services`; tìm kiếm và thao tác trực tiếp qua `/api/services`, `/api/services/{serviceId}`. Tùy chọn lồng dưới `/api/services/{serviceId}/options[/{optionId}]`; tùy chọn thuộc dịch vụ khác trả 404. Bỏ `POST /api/services` và toàn bộ `/api/service-options`.
- **Khách hàng:** `POST /api/customers/{customerId}/pets` không còn nhận `customerId` trong body.
- **Phòng:** `POST /api/rooms` trả 201 kèm phòng vừa tạo, `PATCH /api/rooms/{id}` trả 200 kèm phòng sau cập nhật, thay cho việc trả toàn bộ danh sách phòng (OPS-01). Phản hồi 201 có `Location` tới `GET /api/rooms/{id}` (route đọc một phòng mới thêm). Dữ liệu phòng trả về có thêm `status`. `roomName`, `roomType` bắt buộc, bỏ khoảng trắng đầu cuối, không rỗng, tối đa 100 và 50 ký tự; tên trùng trả 409 `Duplicate`.
- **Đánh đổi:** đây là thay đổi phá vỡ hợp đồng với WPF, không giữ route cũ làm alias như D-09 vì ngữ nghĩa PUT (ghi đè) và PATCH (một phần) khác nhau. Hai alias cũ `/api/room` và `PATCH /api/booking/{id}` đã được gỡ (xem D-09).

## D-11. Ghi người thực hiện (audit tối thiểu)

- **Thiết kế gốc:** chỉ lưu thời điểm (`cancelled_at`, `paid_at`, `assigned_at`, `revoked_at`), không lưu ai làm.
- **Hiện tại:** thêm `booking.cancelled_by_account_id`, `billing.payment.collected_by_account_id`, `operation.staff_assignment.assigned_by_account_id` và `revoked_by_account_id`.
- **Ranh giới module:** mỗi module chỉ ghi cột trong schema của mình. Cột là ID logic sang `petspa_auth.accounts`, không FK, không join chéo schema.
- **Ngoại lệ so với BR-GEN-02:** không gọi contract Auth để xác minh trước khi ghi, vì ID lấy từ claim `account_id` của token server đã ký và đã xác thực, client không gửi được giá trị này.
- **Đánh đổi:** chỉ biết ai làm thao tác nào, không lưu giá trị cũ khi sửa dữ liệu. Bản ghi có trước migration để NULL. API chưa trả các cột này.

## D-12. Giờ nghiệp vụ là giờ Việt Nam (UTC+7)

- **Thiết kế gốc:** ca làm lưu `shift_date`, `start_time`, `end_time` không kèm múi giờ; phiên, booking, phân công lưu `timestamptz` UTC. Thiết kế không nói hai loại so với nhau thế nào.
- **Trước đây:** code lấy ngày và giờ của mốc UTC rồi so thẳng với ca. Ca 09:00–12:00 do quản lý nhập theo giờ Việt Nam bị hiểu là 16:00–19:00 giờ Việt Nam, nên phân công lệch 7 tiếng. Kiểm tra "phiên không vượt qua ranh giới ngày" cũng cắt ngày ở 07:00 sáng giờ Việt Nam.
- **Hiện tại:** ngày và giờ của ca là giờ Việt Nam. Mọi phép so giữa ca và mốc UTC đi qua `PetSpa.SharedKernel.Domain.BusinessTime` (độ lệch cố định +7, Việt Nam không đổi giờ mùa hè): phân công, đổi giờ phiên, tra nhân viên rảnh, sửa và hủy ca. Nội dung thông báo gửi nhân viên ghi giờ Việt Nam. Bộ lọc `GET /api/bookings?date=` lấy trọn một ngày giờ Việt Nam. Ngày sinh khách và thú cưng không được sau hôm nay theo giờ Việt Nam.
- **Không đổi:** cột và hợp đồng API giữ nguyên; `timestamptz` vẫn ghi UTC; client vẫn gửi mốc thời điểm kèm múi giờ.
- **Đánh đổi:** múi giờ cố định trong code. Mở chi nhánh ở múi giờ khác thì phải chuyển `BusinessTime` sang cấu hình theo chi nhánh. Ca đã nhập trước thay đổi này vẫn đúng nếu quản lý đã nhập theo giờ Việt Nam.

## D-13. Không vô hiệu hóa nhân viên còn việc dang dở

- **Thiết kế gốc:** quản lý chuyển nhân viên sang INACTIVE mà không có điều kiện về ca hay phân công.
- **Hiện tại:** `DELETE /api/staff/{id}` và `PATCH /api/staff/{id}` với `status = INACTIVE` trả 409 khi nhân viên còn:
  - phân công còn hiệu lực trên phiên WAITING hoặc IN_PROGRESS, hoặc
  - ca WORKING, hoặc ca SCHEDULED từ hôm nay (giờ Việt Nam) trở đi.
  Thông báo lỗi nêu số phân công và số ca còn lại. Quản lý đổi người cho phiên (OPS-07A), rút phân công, hủy hoặc kết thúc ca rồi mới vô hiệu hóa.
- **Không chặn:** ca SCHEDULED của những ngày đã qua (ca bị bỏ quên không khóa nhân viên mãi); tắt tài khoản đăng nhập ở Auth (chỉ chặn đăng nhập, hồ sơ vẫn ACTIVE).
- **Lý do:** trước đây vô hiệu hóa để lại phiên có người làm không còn hoạt động; đến lúc đổi giờ phiên mới báo lỗi, và lịch phiên hiện như đã có người nhận.
- **Đồng thời:** thao tác khóa hàng nhân viên trước khi kiểm tra, nên ca hoặc phân công tạo đúng lúc đó phải chờ và thấy nhân viên đã INACTIVE (D-28).

## D-14. CHECK trong DB cho enum của Customer và Pet

- **Trước đây:** `customer.status`, `customer.gender`, `pet.status`, `pet.species`, `pet.gender` chỉ được kiểm tra ở ứng dụng.
- **Hiện tại:** migration `AddCustomerPetStatusChecks` thêm `ck_customer_status`, `ck_customer_gender`, `ck_pet_status`, `ck_pet_species`, `ck_pet_gender`, cùng dạng với các bảng khác. Giới tính vẫn được NULL.
- **Lưu ý khi triển khai:** migration lỗi nếu DB đang có giá trị ngoài danh sách. Kiểm tra trước bằng `SELECT DISTINCT status, gender FROM customer.customer` và tương tự cho `customer.pet`.

## D-15. Giá trị trạng thái để dành, chưa có luồng ghi

- **Hiện tại:** các giá trị sau có trong enum và CHECK nhưng chưa API nào ghi:
  - `booking.check_out` (cột có CHECK thứ tự với `check_in`);
  - hóa đơn `DRAFT`, `PARTIALLY_PAID`, `CANCELLED` (luồng hiện tại chỉ UNPAID → PAID; `CANCELLED` đã được bộ lọc hóa đơn hiệu lực bỏ qua);
  - thanh toán `PENDING`, `FAILED`, `REFUNDED` (BILL-03 chỉ ghi SUCCESS).
- **Quyết định:** giữ trong schema để không phải đổi CHECK khi làm thanh toán nhiều lần, hủy hóa đơn, hoàn tiền và check-out. Không mở API cho đến khi có use case và business rule tương ứng.
- **Đánh đổi:** client và báo cáo không được giả định các giá trị này xuất hiện; code đọc dữ liệu vẫn phải chịu được chúng.

## D-16. Hóa đơn 0 đồng tự đóng, không ghi khoản thu

- **Thiết kế gốc:** mức giảm được phép bằng tạm tính (BR-BILL-04), nhưng mỗi lần thu phải lớn hơn 0 (BR-BILL-07).
- **Trước đây:** hóa đơn giảm 100% hoặc chỉ có dịch vụ giá 0 nằm ở UNPAID mãi, booking không bao giờ sang PAID.
- **Hiện tại:** khi tổng phải thu bằng 0, `PATCH /api/invoices/{id}` và `POST /api/invoices` chuyển hóa đơn và booking sang PAID trong một giao dịch và **không** tạo dòng `billing.payment`. Booking từ chối thì hoàn tác cả mức giảm và trả 409. Gửi lại đúng mức giảm đó trả kết quả cũ. Hóa đơn 0 đồng bị kẹt từ trước được đóng khi gửi lại `POST /api/invoices` với `bookingId`.
- **Đánh đổi:** giảm 100% là thao tác không hoàn tác được qua API; client nên hỏi xác nhận trước khi gửi. Hóa đơn PAID có thể không có lần thu nào, nên báo cáo doanh thu phải cộng từ Payment hoặc `total_amount`, không đếm số hóa đơn.

## D-17. Số đăng nhập đổi theo số điện thoại hồ sơ

- **Thiết kế gốc:** số điện thoại hồ sơ chính là số đăng nhập (BR-AUTH-01). Khi Auth có kho tài khoản riêng (D-01), số này được chép sang `accounts.login_phone`.
- **Trước đây:** sửa số trong hồ sơ không sửa `login_phone`. Người dùng vẫn phải đăng nhập bằng số cũ, và chủ mới của số cũ không kích hoạt được tài khoản.
- **Hiện tại:** `PATCH /api/customers/{id}` và `PATCH /api/staff/{id}` có trường `phone` thì đổi `login_phone` trong cùng giao dịch qua `IAccountLoginPhones` (Auth thực hiện việc ghi). Số đang là số đăng nhập của tài khoản khác trả 409 `Duplicate` và hồ sơ giữ nguyên. Token đang dùng vẫn hợp lệ vì mật khẩu và quyền không đổi.
- **Dữ liệu cũ:** tài khoản đã lệch từ trước không tự sửa. Gửi lại số đúng qua PATCH để đồng bộ. Tìm các tài khoản lệch bằng:

  ```sql
  SELECT a.id, a.login_phone, COALESCE(c.phone, s.phone) AS profile_phone
  FROM petspa_auth.accounts a
  LEFT JOIN customer.customer c ON c."Id" = a.customer_id
  LEFT JOIN operation.staff s ON s.id = a.staff_id
  WHERE a.login_phone <> COALESCE(c.phone, s.phone);
  ```

## D-18. Danh sách cá nhân của nhân viên có giới hạn

- **Thiết kế gốc:** OPS-17 và OPS-21 chỉ nói nhân viên tải thông báo, phiên và ca của mình, không nói giới hạn.
- **Trước đây:** ba route `/api/me/...` trả toàn bộ lịch sử. Thông báo được hỏi lại mỗi 30 giây nên chậm dần theo thời gian làm việc.
- **Hiện tại:**
  - `GET /api/me/notifications` trả một trang mới nhất (mặc định 50, tối đa 100), thêm `nextCursor` (số, như hóa đơn) và nhận `cursor`, `pageSize`. `unreadCount` vẫn đếm mọi thông báo chưa đọc, kể cả ngoài trang.
  - `GET /api/me/service-sessions` và `GET /api/me/staff-shifts` vẫn trả mảng, nhận `from`, `to` (ngày giờ Việt Nam, tối đa 92 ngày). Mặc định từ 7 ngày trước đến 30 ngày sau hôm nay. Chỉ gửi một đầu thì đầu kia cách 37 ngày.
  - Phiên WAITING, IN_PROGRESS và ca WORKING luôn có mặt dù nằm ngoài khoảng, để việc chưa xong không bị ẩn. Phiên hoàn tất lọc theo `finished_at`.
- **Đánh đổi:** client không gửi tham số sẽ không còn thấy lịch sử cũ; màn hình lịch sử phải gửi `from`, `to`.

## D-19. Tìm khách theo tên hoặc số điện thoại

- **Thiết kế gốc:** CUS-01 cho quầy chọn khách từ danh sách, CUS-03 yêu cầu hướng sang hồ sơ hiện có khi trùng số, nhưng không có cách tìm.
- **Hiện tại:** `GET /api/customers?keyword=` khớp một phần họ tên (không phân biệt hoa thường) hoặc một phần số điện thoại. Số được bỏ khoảng trắng, dấu chấm, gạch ngang và đổi `+84` thành `0`. Kết quả vẫn phân trang theo D-07 và chỉ gồm khách ACTIVE.
- **Đánh đổi:** tìm tên có phân biệt dấu ("Lan" không ra "Lân"), vì bỏ dấu cần cài extension `unaccent`. Tìm chuỗi con không dùng được index thường; khi số khách lớn thì thêm `pg_trgm`.

## D-20. Khách đặt lại mật khẩu bằng mã của quầy

- **Thiết kế gốc:** không có luồng quên mật khẩu. Sau D-03, khách quên mật khẩu không còn cách nào vào lại tài khoản.
- **Hiện tại:** quầy xác minh khách rồi cấp mã qua `POST /api/auth/customers/{customerId}/password-reset`. Khách tự đặt mật khẩu mới qua `POST /api/auth/password-reset` với `phone`, `password`, `resetToken`.
  - Mã có hiệu lực 15 phút, gắn với tài khoản, số đăng nhập và `token_version`, nên chỉ dùng được một lần. Khách đăng xuất hoặc đổi số trước khi dùng thì phải xin mã mới.
  - Đặt lại thành công gỡ khóa tạm và thu hồi mọi phiên cũ. Mọi lý do từ chối trả cùng một lỗi 400. Giới hạn 10 lần/phút/IP như đăng ký.
- **Lý do:** hệ thống chưa có kênh SMS hay email để gửi mã; cách này giống luồng kích hoạt và quầy không cần biết mật khẩu của khách.
- **Đánh đổi:** người cấp mã có thể tự dùng mã. Log ghi mã tài khoản của người cấp để truy lại; quầy phải xác minh đúng khách trước khi cấp.

## D-21. Lễ tân được giảm giá hóa đơn

- **Thiết kế gốc:** chỉ quản lý được áp dụng giảm giá (BILL-02, BR-BILL-05).
- **Hiện tại:** `PATCH /api/invoices/{id}` dùng chính sách `FrontDesk` như các route hóa đơn khác, nên lễ tân và quản lý đều đặt được mức giảm. Nhân viên, khách và admin vẫn nhận 403. Quy tắc số tiền và trạng thái không đổi.
- **Đánh đổi:** lễ tân có cùng giới hạn với quản lý, tức giảm được tới 100% tạm tính và đóng hóa đơn ngay (D-16). Hóa đơn chưa lưu ai đặt mức giảm.

## D-22. Chỉnh quyền theo actor: staff thấy việc mình làm, roster chỉ STAFF, tự phục vụ tài khoản

- **Thiết kế gốc:** nhân viên chỉ nhận phiên có `bookingDetailId` và phòng, không đọc được thú cưng nên không biết chăm con nào và cần lưu ý gì. Ca, tra rảnh/bận và phân công không lọc role, nên admin, quản lý, lễ tân cũng được xếp ca và giao phiên dù D-06 loại admin khỏi nghiệp vụ quầy. Chỉ quản lý/admin đổi được mật khẩu và hồ sơ nhân sự. `specialNote` chỉ lễ tân ghi dù quản lý có "mọi việc của quầy". Nhân viên được giao nhắc việc đồng nghiệp, quản lý/admin ghi giờ vào/ra ca thay người khác.
- **Hiện tại:**
  - **Thông tin chăm sóc:** phiên của nhân viên được giao có thêm `care` (`petName`, `species`, `weightKg`, `serviceName`, `specialNote`), chỉ đọc, không có thông tin khách. Operation lấy qua `IBookingModule.GetDetailCareContextsAsync`; Booking ghép Customer (`GetPetCareInfosAsync`) và Resource, nên ma trận phụ thuộc module không đổi.
  - **Roster:** chỉ role STAFF được xếp ca, nằm trong danh sách rảnh/bận và nhận phân công (409 với role khác). Ca và phân công cũ của role khác không bị xóa.
  - **Tự phục vụ:** `POST /api/auth/change-password` cho mọi tài khoản (hạn mức 10 lần/phút/IP, riêng với đăng nhập); `GET`/`PATCH /api/me/profile` cho nhân sự, không đổi được role, trạng thái, chức vụ.
  - **`specialNote`:** lễ tân và quản lý cùng ghi (chính sách `CustomerManagement`). Bỏ chính sách `Receptionist` và hàm `IsReceptionist`.
  - **Nhắc việc:** chỉ quầy gửi; nhân viên chỉ nhận. **Vào/ra ca:** chỉ chính nhân viên của ca.
- **Lý do:** mỗi actor chỉ nên được làm điều gắn với vai trò, và cần đủ thông tin để làm việc đó. Giờ vào/ra ca là dữ liệu thực tế nên không ai được ghi hộ.
- **Đánh đổi:** nhân viên quên kết thúc ca thì chưa có ai đóng hộ (BR mục 13). Lễ tân và quản lý đều đọc/ghi `specialNote` nên không phân biệt ai ghi, vì ghi chú chưa lưu người ghi. Đổi mật khẩu thành công thu hồi cả token đang dùng nên client phải đăng nhập lại.

## D-23. Bỏ cột dư thừa và trạng thái PAID của booking

- **Thiết kế gốc:** booking có trạng thái PAID do Billing ghi qua `IBookingModule.MarkPaidAsync` khi thu tiền. Bàn giao lưu tập dòng ở mảng `booking.handed_off_detail_ids`, kèm cờ `legacy_handoff_needs_review` cho dữ liệu cũ. Phiên có thêm `booking_id`. Phân công và thông báo có cờ `is_active`, `is_read` song song với `revoked_at`, `read_at`. Dòng hóa đơn có `quantity` (luôn 1) và `amount` (luôn bằng đơn giá); hóa đơn có `finished_at` (luôn bằng `created_at`).
- **Hiện tại:**
  - **Booking:** dừng ở COMPLETED hoặc CANCELLED. Lịch đã thanh toán là lịch có hóa đơn PAID. Biên nhận thu tiền bỏ trường `bookingStatus`.
  - **Bàn giao:** mỗi dòng có `handed_off_at`; `sessions_created_at` vẫn nằm trên booking. `SyncDetailStatusAsync` chỉ nhận mã dòng. Operation tra phiên theo `booking_details_id`.
  - **Cờ trạng thái:** phân công còn hiệu lực khi `revoked_at IS NULL`; thông báo đã đọc khi `read_at` có giá trị. API bỏ `isActive`, `isRead` khỏi phản hồi; `PATCH /api/me/notifications/{id}` vẫn nhận `{ "isRead": true }`.
  - **Hóa đơn:** dòng chỉ còn `description` và `unitPrice`; API bỏ `quantity`, `amount` của dòng.
  - Index dư cũng được bỏ: `staff_shift(staff_id)`, `service(category_id)`, `booking_details(id, booking_id)`, `staff_assignment(service_session_id, is_active)`, `staff_assignment(staff_id, is_active)`.
- **Lý do:** mỗi thông tin chỉ lưu một nơi để không lệch nhau. Trạng thái thanh toán thuộc Billing; Booking ghi trạng thái thanh toán là vượt ranh giới module.
- **Đánh đổi:** client WPF phải sửa theo các trường đã bỏ. Muốn biết lịch đã thanh toán phải hỏi Billing. Migration Booking dừng nếu còn lịch cần đối soát, và `Down()` không khôi phục được PAID cho lịch đã thu tiền.


## D-24. Lịch đã check-in không hủy được; dịch vụ không làm được thì báo sự cố

- **Thiết kế gốc:** BOOK-04 hủy được lịch CONFIRMED, cả sau bàn giao khi mọi dòng đã hủy. OPS-13 cho quầy hủy phiên WAITING; dòng booking thành CANCELLED và phân công bị thu hồi. BOOK-02 bỏ được dịch vụ của lịch CONFIRMED chưa bàn giao.
- **Hiện tại:**
  - **Hủy lịch:** `DELETE /api/bookings/{id}` chỉ nhận lịch PENDING. Lịch CONFIRMED (đã check-in) trở đi → 409.
  - **Đổi dịch vụ:** lịch CONFIRMED chưa bàn giao chỉ được thêm dịch vụ; gửi `serviceOptionIds` thiếu dòng đang có → 409. Lịch PENDING vẫn thêm, bỏ tự do.
  - **Báo sự cố (OPS-13 mới):** bỏ `DELETE /api/service-sessions/{id}` (giờ trả 405). `POST /api/service-sessions/{id}/incident` với `{ "reason": "..." }` (1–500 ký tự), cho quầy (lễ tân, quản lý) hoặc nhân viên đang được giao. Phiên WAITING hoặc IN_PROGRESS → INTERRUPTED, ghi `incident_reason`, `interrupted_at`, `interrupted_by_account_id`; dòng booking → INTERRUPTED trong cùng giao dịch. Phản hồi 200 là phiên kèm `incident`. Báo lại phiên đã INTERRUPTED → 200, giữ lần báo đầu; phiên COMPLETED → 409.
  - **Phân công:** giữ nguyên để biết ai đã làm; phiên INTERRUPTED không còn chiếm phòng hay nhân viên khi tra rảnh/bận, phân công trùng giờ, hủy ca.
  - **Tính tiền khi bị ngắt giữa chừng:** hóa đơn chỉ gồm các dịch vụ COMPLETED của lịch, theo giá đã chốt khi đặt; dịch vụ INTERRUPTED (dù đã làm dở) không tính phí.
  - **Chốt lịch:** `status = completed` nhận lịch mà mọi dòng đã bàn giao đều COMPLETED hoặc INTERRUPTED, kể cả khi không còn dòng COMPLETED. Lịch như vậy không lập hóa đơn (BILL-01 trả 409) và rời hàng chờ `GET /api/service-sessions/current`.
  - **Nhóm phiên hiện tại:** thêm `interrupted`; bỏ `canCancelBooking`. `canCompleteBooking` bật khi mọi phiên của nhóm đã kết thúc.
  - **Dữ liệu cũ:** phiên CANCELLED và dòng CANCELLED sau bàn giao được giữ nguyên, không chuyển sang INTERRUPTED vì không có lý do sự cố. Lịch CONFIRMED cũ mà mọi phiên đã CANCELLED thì quầy chốt COMPLETED thay vì hủy.
- **Lý do:** khi khách đã check-in, spa đã nhận thú cưng và bắt đầu chuẩn bị; hủy làm mất dấu vết vì sao dịch vụ không thực hiện. Sự cố là tình huống vận hành nên cần lý do và người báo để đối soát, khác với khách đổi ý trước khi đến.
- **Đánh đổi:** lịch PENDING thiếu thông tin vẫn phải sửa trước khi check-in; sau check-in, quầy muốn bỏ dịch vụ khách đổi ý thì phải bàn giao rồi báo sự cố. Dịch vụ dừng giữa chừng không thu phí phần đã làm, spa chịu phần chi phí đó. Client WPF phải bỏ nút hủy phiên và cờ `canCancelBooking`.

## D-25. Operation tự ghi nhận nhóm phiên đã rời hàng chờ của quầy

- **Thiết kế gốc:** `GET /api/service-sessions/current` đọc lịch CONFIRMED hoặc COMPLETED từ Booking theo `bookingId` tăng dần, rồi hỏi Billing để bỏ lịch đã có hóa đơn hiệu lực. Trước D-23, lịch đã thu tiền chuyển PAID nên truy vấn Booking tự loại.
- **Vấn đề:** từ D-23, lịch đã thu tiền vẫn ở COMPLETED. Mỗi lần quầy hỏi lại (15 giây, OPS-22) API phải quét toàn bộ lịch COMPLETED từ trước tới nay, khoảng 2 truy vấn cho mỗi 21 lịch, nên càng chạy lâu càng chậm. Không lọc được bằng một truy vấn vì "COMPLETED trừ đã thanh toán" nằm ở hai module.
- **Hiện tại:**
  - `operation.service_session.queue_closed_at` đánh dấu phiên của nhóm đã rời hẳn hàng chờ. Hàng chờ chỉ đọc phiên có `queue_closed_at IS NULL` (chỉ mục một phần `ix_service_session_open_queue`), rồi gọi Booking (`GetSessionGroupsByDetailIdsAsync`) và Billing (`GetActiveInvoiceStatesAsync`) mỗi module một lần.
  - Nhóm bị đóng khi kết quả không đổi được nữa: lịch có hóa đơn PAID, lịch COMPLETED không có dịch vụ hoàn thành (D-24), lịch CANCELLED của dữ liệu cũ, hoặc phiên mà Booking không còn dòng dịch vụ.
  - Lịch có hóa đơn UNPAID chỉ bị ẩn, vẫn mở: hóa đơn bị hủy thì lịch quay lại hàng chờ với `canCreateInvoice` (BILL-01).
  - Migration `CloseSessionQueue` đóng một lần các nhóm đã xong của dữ liệu hiện có. Phản hồi và cursor không đổi.
- **Lý do:** hàng chờ là dữ liệu của Operation nên Operation tự ghi sổ, không đưa trạng thái thanh toán trở lại Booking (D-23) và không truy vấn chéo schema lúc chạy. Số lần gọi database mỗi lần hỏi cố định, chỉ tỉ lệ với số nhóm đang mở.
- **Đánh đổi:** `GET` có ghi: lần hỏi phát hiện nhóm đã xong thì đánh dấu, câu lệnh chạy lại không đổi gì. Nếu sau này có nghiệp vụ hủy hoặc hoàn tiền hóa đơn PAID (D-15), nghiệp vụ đó phải mở lại nhóm (`queue_closed_at = NULL`). Migration đọc schema `booking` và `billing` một lần, nên Operation phải chạy sau Booking và Billing như hướng dẫn khởi tạo cơ sở dữ liệu.

## D-26. Đơn giản hóa kỹ thuật cho phạm vi đồ án

- **Trước đây:** code có thêm một số kỹ thuật dành cho hệ thống chạy thật ở quy mô lớn: correlation id và log JSON, ETag/304 cho hai route hỏi lại định kỳ (BR-OPS-14), `Idempotency-Key` cho thu tiền (BR-BILL-09) và nhắc việc (BR-OPS-12), khóa PostgreSQL bằng `pg_advisory_xact_lock` và `SELECT … FOR UPDATE/FOR SHARE` (BR-TX-04, BR-TX-07), cùng tiện ích alias route cũ và các tinh chỉnh schema OpenAPI.
- **Hiện tại:**
  - **Log:** console mặc định của ASP.NET Core, mỗi request một dòng (phương thức, đường dẫn, mã trạng thái, thời gian). Không còn header `X-Correlation-ID`; `traceId` trong ProblemDetails là mã request.
  - **Health:** `/health` báo API đang chạy, `/health/ready` chạy thử một câu lệnh trên PostgreSQL và trả 503 khi không kết nối được.
  - **Hỏi lại định kỳ:** `GET /api/service-sessions/current` và `GET /api/me/notifications` luôn trả 200 kèm dữ liệu; không còn `ETag`, `If-None-Match`, 304.
  - **Thu tiền:** bỏ header `Idempotency-Key` và cột `billing.payment.idempotency_key`. Gửi lại khi hóa đơn đã PAID trả 409 vì hóa đơn không còn UNPAID; client tải lại hóa đơn để in biên nhận. `ck_payment_method` nhận `CASH`, `BANK_TRANSFER`, `CARD`, `E_WALLET` (API vẫn chỉ ghi hai giá trị đầu).
  - **Nhắc việc:** bỏ `Idempotency-Key` và cột `operation.staff_notification.idempotency_key`; mỗi lần gửi tạo một thông báo mới.
  - **Đồng thời:** các thao tác ghi dùng giao dịch EF Core thông thường (`BeginTransactionAsync`), không còn khóa advisory. Khóa hàng từng bị bỏ ở đây và đã được đưa lại ở D-28. Ràng buộc trong DB (unique, CHECK, khóa ngoại) vẫn chặn dữ liệu sai như cũ.
  - Migration `RemoveIdempotencyKey` của Billing và Operation xóa hai cột cùng chỉ mục unique.
- **Lý do:** đồ án chạy với một quầy và vài nhân viên, số request đồng thời rất thấp. Bỏ các kỹ thuật này giúp code ngắn và dễ giải thích hơn mà không đổi quy tắc nghiệp vụ.
- **Đánh đổi:**
  - Bỏ khóa hàng từng cho phép hai request ghi cùng lúc vượt qua kiểm tra trạng thái; D-28 đã sửa.
  - Client hỏi lại định kỳ nhận lại toàn bộ body mỗi nhịp.
  - Client WPF nên bỏ các header `If-None-Match`, `Idempotency-Key`, `X-Correlation-ID`; nếu vẫn gửi thì server bỏ qua, không báo lỗi.

## D-27. Gợi ý dịch vụ bằng Gemini

- **Thiết kế gốc:** không có; khách chỉ tìm dịch vụ theo tên và danh mục.
- **Hiện tại:**
  - `POST /api/services/suggestions` nhận mô tả nhu cầu, loài và cân nặng, trả tối đa 5 tùy chọn đang bán kèm lý do. Chỉ khách hàng được gọi (chính sách `CustomerOnly`), 5 lần mỗi phút cho mỗi khách.
  - Server lọc trước các tùy chọn đặt được theo loài và cân nặng. Gemini chỉ chọn mã và viết lý do; mã lạ hoặc trùng bị loại, tên, giá và thời lượng luôn lấy từ database.
  - Gemini lỗi, hết hạn mức, quá 15 giây hoặc chưa cấu hình `Gemini:ApiKey` thì trả 503 `TemporaryFailure`, không tự thử lại. Các tính năng khác không bị ảnh hưởng.
  - Dữ liệu gửi Google: mô tả của khách, loài, cân nặng và danh mục đang bán. Không gửi tên, số điện thoại hay mã khách; không ghi log mô tả và phản hồi.
- **Lý do:** khách không cần biết tên dịch vụ. Đặt ở Resource vì chỉ cần dữ liệu danh mục; client gửi loài và cân nặng nên Resource không phải tham chiếu Customer.
- **Đánh đổi:** phụ thuộc dịch vụ ngoài và hạn mức của khóa. Ở free tier, Google được dùng nội dung gửi lên để cải thiện sản phẩm, nên client phải nhắc khách không nhập thông tin cá nhân. Lý do do AI viết có thể chưa chính xác; đây là gợi ý, không phải tư vấn thú y.

## D-28. Khóa hàng cho các thao tác ghi có kiểm tra trước

- **Trước đây:** D-26 bỏ mọi khóa. Hai request ghi chồng lên nhau cùng đọc trạng thái cũ rồi cùng ghi. Test với PostgreSQL thật tái hiện được: một hóa đơn có hai khoản thu, giảm giá sau khi đã thu tiền, lịch vừa được tiếp nhận vừa bị hủy, hai ca trùng giờ, hai phiên trùng phòng hoặc trùng nhân viên, và hai admin vô hiệu hóa lẫn nhau đến khi không còn admin nào.
- **Hiện tại:** thao tác ghi khóa hàng gốc bằng `SELECT … FOR UPDATE` trong giao dịch, **rồi mới** đọc dữ liệu và kiểm tra. Request đến sau chờ, đọc được kết quả của request trước và trả 409, hoặc trả lại kết quả cũ nếu là gửi lại bàn giao.

  | Hàng được khóa | Thao tác |
  | --- | --- |
  | `billing.invoice` | Giảm giá, thu tiền, tự ghi nhận hóa đơn 0 đồng |
  | `booking.booking` | Sửa, tiếp nhận, hủy, chốt lịch; bàn giao; đồng bộ trạng thái dòng từ phiên |
  | `operation.service_session` | Đổi kế hoạch, bắt đầu, hoàn tất, báo sự cố, phân công, đổi người, rút phân công |
  | `operation.room` | Bàn giao, đổi kế hoạch, bắt đầu phiên, sửa phòng |
  | `operation.staff` | Tạo, sửa, hủy, vào và kết thúc ca; phân công; đổi giờ phiên đã phân công; sửa hoặc vô hiệu hóa nhân viên |
  | `petspa_auth.accounts` của các admin | Tắt tài khoản, hạ vai trò hoặc vô hiệu hóa admin |

- **Thứ tự khóa:** phiên, phòng, nhân viên, tài khoản; nhiều hàng cùng loại thì theo mã tăng dần. Bàn giao khóa lịch trước phòng; bắt đầu phiên khóa phòng trước lịch, nhưng lịch đang bàn giao lần đầu chưa có phiên nào nên hai thao tác không chờ vòng tròn lẫn nhau.
- **Lý do:** quy tắc "một khoản thu cho mỗi hóa đơn", "không trùng phòng, không trùng ca" và "luôn còn một admin" không diễn đạt được đủ bằng ràng buộc trong bảng. Khóa hàng chỉ chặn đúng bản ghi liên quan nên không cần khóa advisory hay `Idempotency-Key`, và không đổi API hay cấu trúc bảng.
- **Đánh đổi:** request thứ hai trên cùng bản ghi phải chờ request trước xong. Thao tác ghi mới có kiểm tra trước phải tự khóa hàng gốc; `ConcurrencyTests` là nơi thêm test cho trường hợp đó.

---

Khi thêm một điểm lệch mới, ghi mục `D-xx` theo cùng khuôn: thiết kế gốc, cách làm hiện tại, lý do, kèm đánh đổi nếu có.
