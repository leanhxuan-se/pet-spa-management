# Các quyết định lệch so với thiết kế gốc

Thiết kế gốc gồm ERD, Quy tắc nghiệp vụ và Use Case (bản 3.0, 19/11/2026), lưu cục bộ trong `docs/Base/`. Tài liệu này ghi các điểm code **cố ý** làm khác thiết kế đó, để người đọc không coi chúng là lỗi. Mỗi mục nêu thiết kế gốc, cách làm hiện tại và lý do.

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
- **Áp dụng nghiệp vụ:** ghi phòng chỉ cho manager (OPS-01). Ghi `specialNote` chỉ cho receptionist trên mọi đường (BR-CUS-08, BR-OPS-11). Manager vẫn tạo và sửa thú cưng nhưng không được gửi trường `specialNote`.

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
  - `PATCH /api/pets/{id}` nhận cả `specialNote` (chỉ lễ tân), thay cho `PUT /api/pets/{id}/special-note`.
  - `PATCH /api/invoices/{id}` với `discountAmount` thay cho `PUT /api/invoices/{id}/discount`.
- **Tài nguyên con:** `PATCH /api/service-sessions/{id}/assignments/{assignmentId}` (thay người), `PATCH /api/me/notifications/{id}` với `{ "isRead": true }` (thay `PUT .../read`, vẫn trả 204).
- **Resource:** dịch vụ tạo và liệt kê qua `/api/categories/{categoryId}/services`; tìm kiếm và thao tác trực tiếp qua `/api/services`, `/api/services/{serviceId}`. Tùy chọn lồng dưới `/api/services/{serviceId}/options[/{optionId}]`; tùy chọn thuộc dịch vụ khác trả 404. Bỏ `POST /api/services` và toàn bộ `/api/service-options`.
- **Khách hàng:** `POST /api/customers/{customerId}/pets` không còn nhận `customerId` trong body.
- **Phòng:** `POST /api/rooms` trả 201 kèm phòng vừa tạo, `PATCH /api/rooms/{id}` trả 200 kèm phòng sau cập nhật, thay cho việc trả toàn bộ danh sách phòng (OPS-01). Phản hồi 201 có `Location` tới `GET /api/rooms/{id}` (route đọc một phòng mới thêm). Dữ liệu phòng trả về có thêm `status`. `roomName`, `roomType` bắt buộc, bỏ khoảng trắng đầu cuối, không rỗng, tối đa 100 và 50 ký tự; tên trùng trả 409 `Duplicate`.
- **Đánh đổi:** đây là thay đổi phá vỡ hợp đồng với WPF, không giữ route cũ làm alias như D-09 vì ngữ nghĩa PUT (ghi đè) và PATCH (một phần) khác nhau. Hai alias cũ `/api/room` và `PATCH /api/booking/{id}` đã được gỡ (xem D-09).

---

Khi thêm một điểm lệch mới, ghi mục `D-xx` theo cùng khuôn: thiết kế gốc, cách làm hiện tại, lý do, kèm đánh đổi nếu có.
