# Hợp đồng API cho client WPF

Tài liệu tóm tắt cách WPF gọi PetSpa API. Chi tiết từng route nằm trong `openapi.yaml`; các quyết định khác thiết kế gốc nằm trong `docs/decisions.md`.

## 1. Đăng nhập và phiên

- `POST /api/auth/login` với `{ phone, password }` trả `accessToken`, `tokenType` (`Bearer`), `expiresAtUtc`, `role` và `user` (`id`, `fullName`, `phone`). Token mặc định có hạn 15 phút và không có refresh token.
- Mở màn hình theo `role`: `customer` → hồ sơ khách; `receptionist`, `manager` → quầy; `staff` → danh sách việc; `admin` → quản trị nhân viên, ca và tài khoản (admin không dùng nghiệp vụ quầy, xem D-06).
- Gửi `Authorization: Bearer <token>` cho mọi request.
- **401**: token hết hạn, bị thu hồi hoặc tài khoản bị tắt → quay về màn hình đăng nhập. Đăng nhập sai 5 lần liên tiếp bị chặn 15 phút nhưng vẫn trả 401 như sai mật khẩu; hãy hiển thị một thông báo chung.
- **403**: thiếu quyền → hiển thị "không đủ quyền", giữ nguyên màn hình.
- Đổi `phone` của khách hàng hoặc nhân viên cũng đổi số đăng nhập; phiên đang dùng không bị ngắt. Số đang thuộc tài khoản khác trả 409 `Duplicate`.
- Khách quên mật khẩu: quầy lấy mã qua `POST /api/auth/customers/{id}/password-reset` (`resetToken`, 15 phút, dùng một lần), khách đặt mật khẩu mới qua `POST /api/auth/password-reset` `{ phone, password, resetToken }` (204). Mọi phiên cũ của khách bị ngắt.
- Đăng xuất: `POST /api/auth/logout`, rồi xóa token phía client.
- Tự đổi mật khẩu (mọi role, D-22): `POST /api/auth/change-password` `{ currentPassword, newPassword }` (204). Server thu hồi mọi token kể cả token đang dùng, nên WPF xóa token và chuyển về màn hình đăng nhập ngay sau 204. Sai mật khẩu hiện tại hoặc mật khẩu mới trùng mật khẩu cũ → 400; quá 10 lần/phút/IP → 429.
- Hồ sơ của mình (nhân viên mọi role): `GET /api/me/profile`, `PATCH /api/me/profile` (chỉ `fullName`, `gender`, `dateOfBirth`, `email`, `phone`, `avatarUrl`; `role`, `status`, `position`, `hiredDate`, `note` gửi vào bị 400). Đổi `phone` đổi luôn số đăng nhập; trùng số → 409. Admin dùng cùng màn hình này; khách sửa hồ sơ qua `/api/customers/{id}`.

## 2. Lỗi

Mọi lỗi 4xx/5xx là `application/problem+json` (xem README, mục "Định dạng lỗi"). WPF chỉ cần một parser:

- `code`: rẽ nhánh xử lý (`ValidationFailed`, `Unprocessable`, `Forbidden`, `ResourceNotFound`, `Conflict`, `Duplicate`, `TemporaryFailure`...).
- `errors`: gắn thông báo vào từng ô nhập theo tên trường; có thể có tên trường không thuộc hợp đồng (gửi thừa trường bị từ chối 400).
- `detail`: thông điệp tiếng Việt hiển thị cho người dùng.
- `traceId`: hiện kèm khi báo lỗi để đối chiếu với log server.
- **409**: trạng thái đã đổi → tải lại dữ liệu rồi cho người dùng thử lại. **503**: lỗi ghi tạm thời, thao tác đã hoàn tác → cho thử lại. Lỗi dữ liệu (trùng, thiếu, quá dài) luôn là 400 hoặc 409, không bao giờ 503, nên không tự thử lại.

## 3. Hỏi lại định kỳ (BR-OPS-14)

| Màn hình | Route | Chu kỳ mặc định |
| --- | --- | --- |
| Quầy theo dõi nhóm phiên (OPS-22) | `GET /api/service-sessions/current` | 15 giây |
| Nhân viên đọc thông báo (OPS-17/21) | `GET /api/me/notifications` | 30 giây |

- Chu kỳ là cấu hình phía client. Tạm dừng khi rời màn hình hoặc đăng xuất; bỏ nhịp nếu request trước chưa xong.
- Mỗi nhịp nhận 200 kèm toàn bộ trang; WPF so với dữ liệu đang hiện để quyết định có vẽ lại không.
- Báo "nhóm sẵn sàng" một lần cho mỗi `bookingId`, không báo lại ở mỗi nhịp.

## 4. Thử lại khi lỗi

Server không dùng `Idempotency-Key` (D-26). Khi thử lại thu tiền (`POST /api/invoices/{id}/payments`) sau timeout, mất mạng hoặc 503:

- Nhận 201: lần thu được ghi.
- Nhận 409: hóa đơn đã `PAID`, nghĩa là lần gửi trước đã thành công (kể cả khi hai lần gửi chồng lên nhau, D-28). Tải lại `GET /api/invoices/{id}` để lấy khoản thu và in biên nhận.
- Nhắc việc (`POST /api/service-sessions/{id}/notifications`) gửi lại sẽ tạo thêm một thông báo. WPF khóa nút cho đến khi request trước xong.

## 5. Phân trang

| Danh sách | Dạng phản hồi | Tham số trang sau |
| --- | --- | --- |
| customers, staff, rooms, categories, services, categories/{id}/services | `{ items, nextCursor }` | `cursor`, `pageSize` (1–100) |
| bookings, staff-shifts | `{ items, nextCursor }` | `cursor`, `pageSize` |
| invoices | `{ items, nextCursor }` (số) | `cursor`, `pageSize` |
| me/notifications | `{ unreadCount, items, nextCursor }` (số) | `cursor`, `pageSize` (mặc định 50) |
| service-sessions/current | `{ items, nextAfterBookingId }` | `afterBookingId`, `pageSize` |

Cursor là chuỗi mờ: chỉ gửi lại giá trị server đã trả, không tự tạo. `nextCursor` null nghĩa là hết dữ liệu. Đổi bộ lọc thì bắt đầu lại từ trang đầu.

- Tìm khách: `GET /api/customers?keyword=` theo một phần tên hoặc số điện thoại.
- Nhân viên: chỉ hỏi lại định kỳ trang thông báo đầu tiên; `unreadCount` đếm cả thông báo ngoài trang.
- `GET /api/me/service-sessions` và `GET /api/me/staff-shifts` vẫn trả mảng nhưng mặc định chỉ gồm 7 ngày trước đến 30 ngày sau hôm nay, cùng mọi phiên chưa xong và ca đang làm. Màn hình lịch sử gửi `from`, `to` (`yyyy-MM-dd`, tối đa 92 ngày).

## 6. Luồng quầy E2E-01

| Bước | Thao tác | Route | Điều kiện bật nút |
| --- | --- | --- | --- |
| 1 | Tạo lịch | `POST /api/bookings` | Khách và thú cưng ACTIVE; tùy chọn đúng loài/cân nặng; giờ hẹn không ở quá khứ |
| 2 | Tiếp nhận khách | `PATCH /api/bookings/{id}` `{ status: "confirmed" }` | Lịch PENDING. Hủy lịch (`DELETE /api/bookings/{id}`) chỉ bật khi PENDING |
| 3 | Tra phòng, nhân viên | `GET /api/rooms/available`, `GET /api/staff/available` | — |
| 4 | Bàn giao nhóm phiên | `POST /api/service-sessions` | Lịch CONFIRMED, chưa bàn giao |
| 5 | Phân công | `POST /api/service-sessions/{id}/assignments` | Phiên WAITING |
| 6 | Nhân viên bắt đầu/hoàn tất | `PATCH /api/service-sessions/{id}` `{ status: "IN_PROGRESS" }` / `{ status: "COMPLETED" }` | Nhân viên có phân công còn hiệu lực |
| 7 | Chốt lịch | `PATCH /api/bookings/{id}` `{ status: "completed" }` | Nhóm có `canCompleteBooking = true` (kể cả khi mọi phiên INTERRUPTED; khi đó không lập hóa đơn) |
| 8 | Báo sự cố (dịch vụ không làm được) | `POST /api/service-sessions/{id}/incident` `{ reason }` | Phiên WAITING hoặc IN_PROGRESS; quầy hoặc nhân viên đang được giao. Lịch đã check-in không có nút hủy (D-24) |
| 9 | Lập hóa đơn | `POST /api/invoices` | Nhóm có `canCreateInvoice = true`; lỗi thì chỉ thử lại bước này |
| 10 | Giảm giá (receptionist, manager) | `PATCH /api/invoices/{id}` `{ discountAmount }` | Hóa đơn UNPAID; giảm hết tạm tính thì hóa đơn chuyển PAID ngay và bỏ qua bước 11, nên hỏi xác nhận trước |
| 11 | Thu tiền | `POST /api/invoices/{id}/payments` | Hóa đơn UNPAID |

Các cờ `canCompleteBooking`, `canCreateInvoice` trong `GET /api/service-sessions/current` do server tính; WPF dùng trực tiếp để khóa hoặc mở nút, không tự suy ra từ trạng thái phiên.

## 7. Quyền theo vai trò trên giao diện

- Receptionist và manager thấy ô ghi chú đặc biệt (`specialNote`) và được gửi trường này trong `PATCH /api/pets/{id}` (D-22). Admin, nhân viên và khách không có quyền (403).
- Nhân viên xem phiên được giao kèm `care` (`petName`, `species`, `weightKg`, `serviceName`, `specialNote`) trong `GET /api/me/service-sessions` và `GET /api/service-sessions/{id}`; chỉ đọc, không có tên hay số điện thoại khách. Phân công bị thu hồi thì phiên không còn xem được. `care` có thể `null` khi quầy xem danh sách phiên.
- Chỉ nhân viên role STAFF được xếp ca và nhận phân công: danh sách chọn người (`/api/staff/available`, `/unavailable`) chỉ trả STAFF, xếp role khác trả 409.
- Gửi nhắc việc (`POST /api/service-sessions/{id}/notifications`) chỉ dành cho quầy; nhân viên chỉ nhận. Nút vào/kết thúc ca (`PATCH /api/staff-shifts/{id}` với `status`) chỉ hiện cho chính nhân viên của ca; quản lý và admin nhận 403.
- Chỉ manager thấy thao tác thêm/sửa phòng và ghi danh mục dịch vụ.
- Receptionist và manager đều thấy thao tác giảm giá trên hóa đơn UNPAID (D-21).
- Ẩn nút chỉ hỗ trợ trải nghiệm; server luôn tự kiểm tra quyền.

## 8. Gợi ý dịch vụ bằng AI (D-27)

- Chỉ tài khoản khách: `POST /api/services/suggestions` `{ description, species, weight }`; `description` 3–500 ký tự, `weight` có thể bỏ. Tài khoản nhân sự nhận 403.
- Trả `{ items }`, tối đa 5 mục đã xếp theo mức phù hợp. Dùng `optionId` cho `serviceOptionIds` khi đặt lịch. `items` rỗng thì mời khách xem danh mục.
- Server chờ Gemini tối đa 15 giây: đặt timeout phía client dài hơn (ví dụ 20 giây), hiện trạng thái đang xử lý và khóa nút.
- **503**: báo tạm thời chưa gợi ý được, vẫn cho xem danh mục; không tự thử lại. **429**: quá 5 lần/phút, chờ rồi thử lại.
- Ghi chú cạnh ô nhập: nội dung được gửi cho AI của Google, không nhập thông tin cá nhân; gợi ý không thay thế bác sĩ thú y.

## 9. Thay đổi cần chuyển đổi

- `docs/decisions.md` mục D-09: `customerId`, `avatarUrl`, `/api/rooms` và `PATCH /api/bookings/{id}` (route cũ `/api/room` và `PATCH /api/booking/{id}` đã gỡ, trả 404), và các danh sách đã chuyển sang dạng trang.
- `docs/decisions.md` mục D-10: mọi cập nhật chuyển sang `PATCH` một phần (chỉ gửi trường cần sửa); gộp sửa lịch, đổi dịch vụ và chuyển trạng thái booking vào `PATCH /api/bookings/{id}`; vào/kết thúc ca và bắt đầu/hoàn tất phiên chuyển thành `PATCH` với `status`; dịch vụ và tùy chọn dịch vụ dùng route lồng dưới danh mục và dịch vụ; `POST /api/rooms` trả 201 kèm phòng vừa tạo và `PATCH /api/rooms/{id}` trả phòng sau cập nhật, không còn trả cả danh sách phòng; phòng trả về có thêm `status`, có thêm `GET /api/rooms/{id}` và 201 có header `Location`; tên phòng trùng trả 409 `Duplicate`.
- `docs/decisions.md` mục D-26: bỏ `ETag`/`If-None-Match`/304 ở hai route hỏi lại định kỳ, bỏ header `Idempotency-Key` khi thu tiền và nhắc việc, bỏ header `X-Correlation-ID`. Gửi các header này không gây lỗi; server bỏ qua.
