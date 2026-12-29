# PET SPA MANAGEMENT — QUY TẮC NGHIỆP VỤ

| | |
|---|---|
| **Mã tài liệu** | PETSPA-BR-03 |
| **Phiên bản** | 4.0 (thay bản 3.0 ngày 19/11/2026) |
| **Ngày cập nhật** | 30/12/2026 |
| **Phạm vi** | 6 module (Auth + 5 module nghiệp vụ), 51 luồng trong `UseCase_v4.md` |
| **Nguồn đối chiếu** | Service/endpoint hiện tại, `openapi.yaml`, `docs/decisions.md` (D-01 → D-28) |
| **Nhóm thực hiện** | Lê Anh Xuân · Đỗ Hoàng Huy · Bùi Phạm Hồng Kha |

> Bản này mô tả quy tắc **server đang thực thi**. Mã quy tắc giữ nguyên bản 3.0 để tra ngược; quy tắc đổi nội dung gắn **[Đổi]**, quy tắc mới gắn **[Mới]**. Quy tắc bắt buộc luôn thực thi ở server; ẩn nút trên WPF chỉ hỗ trợ trải nghiệm.

## 1. Nguyên tắc chung

| Mã | Quy tắc | Nơi thực thi |
|---|---|---|
| BR-GEN-01 | Mỗi dữ liệu có đúng một module sở hữu. Module khác không ghi trực tiếp bảng/DbContext của module đó. | Contract + architecture test |
| BR-GEN-02 | FK vật lý chỉ trong cùng schema. Tham chiếu qua schema là ID logic, được xác minh qua contract của module sở hữu trước khi ghi. | Application + contract |
| BR-GEN-03 | Không hard-delete dữ liệu có lịch sử. `DELETE` trên khách/thú cưng/danh mục/dịch vụ/tùy chọn/nhân viên chuyển INACTIVE; booking/phiên/ca/phân công dùng trạng thái kết thúc hoặc thu hồi. | Domain/Application |
| BR-GEN-04 | Tiền `numeric(18,2)` VND, tối đa 2 chữ số thập phân; cân nặng/chiều cao `numeric(6,2)`; thời lượng `integer` phút. | Validation + DB |
| BR-GEN-05 | Thời điểm thực tế lưu UTC. Mọi thời điểm client gửi lên (giờ hẹn, giờ dự kiến) phải là UTC (hậu tố `Z`). | API + persistence |
| BR-GEN-06 | Client không gửi giá trị server-owned: id, created_at, updated_at, last_login_at, check_in, started_at, finished_at, paid_at, giá snapshot, tổng tiền. | DTO + handler |
| BR-GEN-07 | Lệnh đổi trạng thái kiểm tra trạng thái hiện tại; transition sai trả 409. Lặp lại lệnh đã thành công trả kết quả cũ, không ghi lại mốc thời gian. | Domain/Application + unique index |
| BR-GEN-08 | Chỉ lưu `password_hash`. Không log password, token, connection string. | Auth + logging |
| BR-GEN-09 **[Mới, D-10]** | Mọi cập nhật dùng `PATCH` một phần: trường không gửi giữ nguyên; `null` chỉ xóa được các trường tùy chọn được liệt kê trong D-10; body rỗng hoặc có trường ngoài hợp đồng trả 400. ID tài nguyên nằm trên URL; ID cha của route lồng không gửi trong body. | Endpoint binding + validator |
| BR-GEN-10 **[Mới, D-07]** | Danh sách lớn phân trang cursor: `{ items, nextCursor }`, `pageSize` 1–100 (mặc định 50; booking mặc định 25). Danh sách rỗng trả 200. | Query service |

## 2. Xác thực và phân quyền

| Mã | Quy tắc | Nơi thực thi |
|---|---|---|
| BR-AUTH-01 **[Đổi, D-01/D-08]** | Chỉ đăng nhập được khi tài khoản trong `petspa_auth.accounts` đang bật, không bị khóa tạm, hồ sơ gắn kèm ACTIVE và mật khẩu đúng. Sai 5 lần liên tiếp → chặn đăng nhập mới 15 phút; vẫn trả 401 chung để không lộ tài khoản tồn tại. | Auth |
| BR-AUTH-02 | JWT mang role và `customer_id` hoặc `staff_id`; hạn 15 phút, không có refresh token. | Auth |
| BR-AUTH-03 **[Đổi, D-06]** | Phân quyền theo role qua policy có tên (mục 9). Admin chỉ dùng `ManagerOrAdmin`: quản lý nhân viên, ca làm, tài khoản nhân viên; mọi nghiệp vụ quầy trả 403 cho admin. | Authorization policy |
| BR-AUTH-04 **[Đổi, D-02]** | Khách và nhân sự dùng chung `POST /api/auth/login` với `phone`, `password`. Giới hạn 30 lần/phút/IP (register 10 lần/phút/IP), vượt trả 429. | Auth + rate limiter |
| BR-AUTH-05 | Đăng nhập thành công ghi `last_login_at`, đặt lại bộ đếm sai, nâng cấp hash nếu cần; trả `accessToken`, `tokenType`, `expiresAtUtc`, `role`, `user` (id, fullName, phone). | Auth |
| BR-AUTH-06 **[Đổi, D-04]** | Mỗi request so token với `token_version` của tài khoản và `access_stamp` của hồ sơ. Đăng xuất (`POST /api/auth/logout`), đổi mật khẩu, tắt tài khoản, hồ sơ đổi role/INACTIVE đều làm token cũ hết hiệu lực ngay. Kho tài khoản không phản hồi → 503. | Auth middleware |
| BR-AUTH-07 **[Mới, D-03]** | Quầy cấp mã kích hoạt cho khách (`POST /api/auth/customers/{customerId}/activation`), mã gắn với mã khách và số điện thoại, hiệu lực 15 phút. Khách tự đặt mật khẩu qua `POST /api/auth/register`. Quầy không biết mật khẩu khách. | Auth |
| BR-AUTH-08 **[Mới]** | Tài khoản nhân sự do quản lý/admin cấp (`POST /api/auth/staff-accounts`) và đổi mật khẩu/bật/tắt (`PATCH /api/auth/staff-accounts/{staffId}`). Quản lý chỉ quản lý được role STAFF và RECEPTIONIST; admin quản lý mọi role. Luôn giữ ít nhất một admin ACTIVE có thể đăng nhập. | Auth + Operation |
| BR-AUTH-09 | WPF gửi Bearer; 401 → quay lại đăng nhập; 403 → báo thiếu quyền. | WPF |
| BR-AUTH-10 **[Mới, D-20]** | Khách quên mật khẩu: quầy xác minh rồi cấp mã (`POST /api/auth/customers/{customerId}/password-reset`), hiệu lực 15 phút, dùng một lần. Khách tự đặt mật khẩu mới qua `POST /api/auth/password-reset` (10 lần/phút/IP); thành công thì gỡ khóa tạm và thu hồi mọi phiên cũ. | Auth |
| BR-AUTH-11 **[Mới, D-22]** | Mọi tài khoản đang đăng nhập (khách và nhân sự) tự đổi mật khẩu của mình qua `POST /api/auth/change-password` `{ currentPassword, newPassword }` (mật khẩu mới 12–128 ký tự, khác mật khẩu cũ; 10 lần/phút/IP, hạn mức riêng với đăng nhập). Sai mật khẩu hiện tại → 400 và tính vào bộ đếm sai đăng nhập. Thành công → 204 và mọi token cũ, kể cả token đang dùng, hết hiệu lực nên client đăng nhập lại. Quản lý/admin không cần đặt hộ mật khẩu khi người dùng còn nhớ mật khẩu cũ. | Auth |
| BR-AUTH-12 **[Mới, D-22]** | Mọi tài khoản nhân sự xem hồ sơ của mình qua `GET /api/me/profile` và sửa qua `PATCH /api/me/profile` với `fullName`, `gender`, `dateOfBirth`, `email`, `phone`, `avatarUrl`. Không sửa được `role`, `status`, `position`, `hiredDate`, `note` (trường ngoài hợp đồng → 400); các trường này chỉ quản lý/admin đổi qua `PATCH /api/staff/{id}`. Đổi `phone` thì số đăng nhập đổi theo (D-17); số của tài khoản khác → 409. | Operation |

## 3. CUSTOMER — Khách hàng và thú cưng

| Mã | Quy tắc | Nơi thực thi |
|---|---|---|
| BR-CUS-01 **[Đổi, D-03]** | Tạo khách cần họ tên và số điện thoại hợp lệ (chuẩn hóa trước khi so trùng). **Không** nhập mật khẩu khi tạo hồ sơ; tài khoản đăng nhập tạo qua BR-AUTH-07. Số trùng trả 409. | Customer + DB UNIQUE |
| BR-CUS-02 | Email nếu có phải hợp lệ và không trùng; PATCH gửi `email: null` để xóa. | Validation + DB |
| BR-CUS-03 | Khách mới ACTIVE. Chuyển ACTIVE/INACTIVE qua `PATCH /api/customers/{id}` (chỉ quầy); không xóa hồ sơ. Đổi trạng thái làm mới `access_stamp`. Đổi `phone` thì số đăng nhập đổi theo trong cùng giao dịch; số của tài khoản khác → 409 (D-17). | Customer |
| BR-CUS-04 | Thú cưng tạo dưới `/api/customers/{customerId}/pets`; khách phải tồn tại và ACTIVE. Không đổi chủ của thú cưng. | Customer |
| BR-CUS-05 | Thú cưng cần `name`, `species` (DOG, CAT, CHICKEN, FISH, OTHER); weight/height > 0 nếu có; ngày sinh không ở tương lai. | Validator + DB CHECK |
| BR-CUS-06 **[Đổi]** | Khách chỉ đọc và sửa hồ sơ của chính mình, **không** sửa `status`; chỉ đọc thú cưng của mình, không tạo/sửa thú cưng. Quầy (lễ tân, quản lý) xem, tạo, sửa khách và thú cưng. Quầy tìm khách ACTIVE bằng `GET /api/customers?keyword=` theo một phần tên hoặc số điện thoại (D-19). | Endpoint + policy |
| BR-CUS-07 | Khách hoặc thú cưng INACTIVE không được dùng cho booking mới. | Customer contract |
| BR-CUS-08 **[Đổi, D-06, D-22]** | **Lễ tân và quản lý** (quầy) ghi `specialNote`, trên mọi đường (tạo và PATCH thú cưng). Nhân viên, khách và admin không gọi được route ghi thú cưng → 403 trước khi ghi bất kỳ trường nào. Không ghi `specialNote` cho thú cưng INACTIVE. Nhân viên được giao phiên chỉ **đọc** ghi chú qua phiên của mình (BR-OPS-17). | Pet endpoint + service |

## 4. RESOURCE — Danh mục, dịch vụ, tùy chọn

| Mã | Quy tắc | Nơi thực thi |
|---|---|---|
| BR-RES-01 | Tên danh mục duy nhất, không rỗng; trùng → 409. | Validator + DB |
| BR-RES-02 **[Đổi, D-10]** | Dịch vụ tạo dưới `/api/categories/{categoryId}/services`; danh mục phải tồn tại. Tên dịch vụ không trùng trong cùng danh mục. PATCH có thể chuyển dịch vụ sang danh mục khác qua `categoryId` trong body. | Resource |
| BR-RES-03 | Chỉ tùy chọn ACTIVE, thuộc dịch vụ và danh mục ACTIVE mới dùng cho booking mới. `DELETE` chuyển INACTIVE. | Resource contract |
| BR-RES-04 | `duration_minutes` > 0, `unit_price` ≥ 0, `min/max_weight` ≥ 0 và `max ≥ min` (kiểm tra sau khi ghép giá trị PATCH với giá trị đang lưu). | Validator + DB CHECK |
| BR-RES-05 **[Đổi]** | Booking chỉ nhận tùy chọn đúng loài của thú cưng; nếu thú cưng đã có cân nặng thì phải nằm trong `[min_weight, max_weight]`. Thú cưng chưa có cân nặng vẫn đặt được. | Booking (BR-BOOK-01/07) |
| BR-RES-06 | Giá dòng booking lấy từ server và lưu snapshot vào `booking_details.unit_price`. | Resource contract + Booking |
| BR-RES-07 **[Đổi]** | Đọc danh mục/dịch vụ/tùy chọn **không cần đăng nhập**. Ghi chỉ cho quản lý (policy `Manager`). Tùy chọn của dịch vụ khác dưới route lồng trả 404. | Endpoint policy |
| BR-RES-08 **[Mới, D-27]** | Khách đăng nhập nhận gợi ý dịch vụ qua `POST /api/services/suggestions` `{ description, species, weight }`: `description` 3–500 ký tự, tối đa 5 tùy chọn, 5 lần/phút mỗi khách. Server chỉ đưa cho Gemini tùy chọn theo BR-RES-03/05 và loại mã lạ hoặc trùng; tên, giá, thời lượng lấy từ DB. Không gửi tên, số điện thoại, mã khách; không ghi log mô tả và phản hồi. Gemini lỗi, quá 15 giây hoặc chưa cấu hình khóa → 503. | Resource |

## 5. BOOKING — Lịch đặt

| Mã | Quy tắc | Nơi thực thi |
|---|---|---|
| BR-BOOK-01 **[Đổi]** | `POST /api/bookings` (quầy) cần `customerId`, `petId`, `bookingTime` UTC **không ở quá khứ** (dung sai 5 phút), `serviceOptionIds` không rỗng, không trùng. Thú cưng thuộc đúng khách, cả hai ACTIVE; tùy chọn hợp lệ theo BR-RES-03/05. | Booking + Customer/Resource contract |
| BR-BOOK-02 | Tạo PENDING, mỗi tùy chọn một dòng ASSIGNED với giá snapshot. Bản sao `contactName`/`contactPhone` lấy từ hồ sơ khách. | Booking |
| BR-BOOK-03 | Không chọn phòng, nhân viên, ca khi tạo booking; các dữ liệu đó thuộc Operation. | API DTO |
| BR-BOOK-04 **[Đổi, D-23, D-24]** | Vòng đời: PENDING → CONFIRMED (tiếp nhận, check-in) → COMPLETED (chốt). Chỉ PENDING → CANCELLED (hủy); lịch đã check-in không hủy được. Booking không có trạng thái thanh toán; lịch đã thu tiền vẫn ở COMPLETED. | Booking |
| BR-BOOK-05 **[Đổi, D-10]** | `PATCH /api/bookings/{id}` nhận `status` = `confirmed` hoặc `completed`. **confirmed:** booking PENDING, có dòng, mọi dòng ASSIGNED và mọi tùy chọn vẫn ACTIVE; ghi `check_in` một lần. **completed** **[Đổi, D-24]**: booking CONFIRMED, đã bàn giao đủ tập dòng, mọi dòng đã kết thúc (COMPLETED, INTERRUPTED hoặc CANCELLED cũ). Mọi dòng INTERRUPTED vẫn chốt được, nhưng không lập hóa đơn. Gửi đúng trạng thái hiện tại → 200 không ghi. | Booking |
| BR-BOOK-06 **[Đổi, D-24]** | `DELETE /api/bookings/{id}` hủy mềm: chỉ booking PENDING. Booking CONFIRMED (đã check-in) → 409; dịch vụ không thực hiện được thì báo sự cố (OPS-13) rồi chốt. Mọi dòng chuyển CANCELLED, ghi `cancelled_at` một lần. Lặp lại → 204. | Booking |
| BR-BOOK-07 **[Đổi, D-10]** | Đổi dịch vụ bằng `serviceOptionIds` trong cùng PATCH: chỉ khi PENDING hoặc CONFIRMED **trước bàn giao**. Dòng giữ lại giữ giá cũ, dòng mới lấy giá hiện tại và phải hợp loài/cân nặng; CONFIRMED (đã check-in) chỉ được **thêm** dòng, bỏ dòng → 409 **[D-24]**. Sau bàn giao, dịch vụ không thực hiện được thì báo sự cố qua OPS-13. | Booking |
| BR-BOOK-08 **[Đổi]** | Thông tin `bookingTime`, `contactName` (1–150 ký tự), `contactPhone` (7–15 chữ số, chuẩn hóa +84 → 0), `note` (gửi `null` để xóa) chỉ sửa khi PENDING. Các phần thông tin → dịch vụ → trạng thái chạy theo thứ tự trong **một giao dịch dưới khóa booking**; một phần lỗi thì không lưu phần nào. | Booking |
| BR-BOOK-09 **[Đổi, D-23]** | Danh sách quầy sắp xếp COMPLETED, CONFIRMED, PENDING, CANCELLED → `bookingTime` tăng (trống cuối) → id tăng; keyset cursor. Lọc theo `date`, `status`, `customerId`, `contactPhone`. | Booking query |
| BR-BOOK-10 **[Đổi, D-23]** | Trạng thái thanh toán chỉ thuộc Billing: lịch đã thanh toán là lịch có hóa đơn PAID. Billing không ghi vào Booking khi thu tiền; không còn `IBookingModule.MarkPaidAsync`. | Billing |
| BR-BOOK-11 **[Mới]** | Khách đăng nhập chỉ đọc được booking của chính mình (`GET /api/bookings/{id}`); danh sách và mọi lệnh ghi chỉ dành cho quầy. | Booking |
| BR-BOOK-12 **[Bỏ, D-23]** | Đã bỏ cờ `legacy_handoff_needs_review`. Migration `RemoveRedundantColumns` dừng lại nếu còn lịch mang cờ này, để đối soát trước khi nâng cấp. | Migration |

## 6. OPERATION — Phòng, nhân sự, ca, phiên, phân công, thông báo

| Mã | Quy tắc | Nơi thực thi |
|---|---|---|
| BR-OPS-01 | Tra phòng (`/api/rooms/available`, `/unavailable`) theo thời điểm server hoặc theo khoảng `startTime`–`endTime` (phải gửi đủ cả hai, start < end). Phòng khả dụng: AVAILABLE và không có phiên WAITING/IN_PROGRESS giao nhau; hai khoảng chỉ chạm điểm cuối không tính trùng. | Operation query |
| BR-OPS-02 | Tra nhân viên rảnh/bận: tra hiện tại xét ca WORKING; tra khoảng xét ca SCHEDULED hoặc WORKING bao phủ trọn khoảng. Phân công còn hiệu lực giao nhau làm nhân viên bận. | Operation query |
| BR-OPS-03 **[Đổi, D-22]** | Ca thuộc một ngày, `end_time > start_time`, chỉ lập cho nhân viên ACTIVE **có role STAFF** (lễ tân, quản lý, admin không có ca → 409), không trùng ca khác cùng ngày. Sửa lịch ca chỉ khi SCHEDULED và lịch mới vẫn phải bao phủ các phiên đã phân công. Hủy chỉ ca SCHEDULED không còn phân công trong khung giờ; ca WORKING/COMPLETED không hủy được. | Operation (OPS-05/06/07) |
| BR-OPS-04 **[Đổi]** | OPS-11 gửi `bookingId` + `items[]` (`bookingDetailId`, `roomId`, `expectedStartAt`, `expectedFinishAt`), không trùng dòng, start < finish. Booking contract khóa booking CONFIRMED và trả tập dòng; tập gửi lên phải **đúng và đủ**. Phòng phải AVAILABLE, không trùng giờ (kể cả giữa các dòng trong cùng nhóm). Ghi phiên WAITING, `sessions_created_at` của booking và `handed_off_at` của từng dòng bàn giao trong một giao dịch. Gửi lại đúng nhóm đã bàn giao → trả nhóm cũ. | Operation + Booking contract |
| BR-OPS-05 **[Đổi, D-10]** | `PATCH /api/service-sessions/{id}` với `roomId`/`expectedStartAt`/`expectedFinishAt` (quầy): chỉ khi WAITING; kiểm tra lại phòng và mọi nhân viên đang được giao (ca bao phủ, không trùng). **[Đổi, D-24]** Không còn hủy phiên (`DELETE` → 405). `POST /api/service-sessions/{id}/incident` với `reason` (1–500 ký tự) báo sự cố: quầy hoặc nhân viên đang được giao; phiên WAITING/IN_PROGRESS → INTERRUPTED, ghi `incident_reason`, `interrupted_at`, `interrupted_by_account_id`; dòng booking → INTERRUPTED cùng giao dịch. Giữ phân công làm lịch sử; phiên INTERRUPTED không chiếm phòng, nhân viên. Báo lại → 200, giữ lần báo đầu. Không gửi chung trường lịch với `status` (400). | Operation + Booking contract |
| BR-OPS-06 **[Đổi, D-22]** | Phân công (quầy): phiên WAITING, có đủ giờ dự kiến **nằm trong cùng một ngày theo giờ Việt Nam** (D-12); nhân viên ACTIVE **role STAFF** (role khác → 409), có ca SCHEDULED/WORKING bao phủ trọn khoảng, không có phân công hiệu lực trùng giờ. Ghi phân công + thông báo ASSIGNED trong một giao dịch. Giao lại đúng người đang giữ → 200, không tạo thông báo mới. | Operation |
| BR-OPS-07 **[Đổi]** | Đổi người (`PATCH .../assignments/{assignmentId}` với `staffId`): phiên WAITING, phân công cũ còn hiệu lực, người mới đủ điều kiện như BR-OPS-06 và chưa có phân công khác trên phiên. Thu hồi bản cũ (`revoked_at`, `replaced_by_assignment_id`; phân công còn hiệu lực khi `revoked_at` trống), tạo bản mới + thông báo REASSIGNED. Chọn đúng người hiện tại → 200 không ghi. Thu hồi (`DELETE`): phiên WAITING; đã thu hồi → 204. | Operation |
| BR-OPS-08 **[Đổi, D-10]** | Bắt đầu: `PATCH` `status=IN_PROGRESS` bởi nhân viên có phân công hiệu lực; phiên WAITING; phòng AVAILABLE và không có phiên khác đang chạy trong phòng. Ghi `started_at` một lần, dòng booking → WORKING. Lặp lại → 200 trả mốc đã ghi. | Operation + Booking contract |
| BR-OPS-09 | Hoàn tất: `status=COMPLETED` bởi nhân viên có phân công hiệu lực; phiên IN_PROGRESS. Ghi `finished_at`, đồng bộ dòng COMPLETED cùng giao dịch; đồng bộ thất bại → hoàn tác. Booking vẫn CONFIRMED. | Operation + Booking contract |
| BR-OPS-10 **[Đổi, D-10, D-22]** | Vào/kết thúc ca: `PATCH /api/staff-shifts/{id}` với `status=WORKING` (từ SCHEDULED) hoặc `COMPLETED` (từ WORKING), **chỉ bởi chính nhân viên của ca** để giờ thực tế không bị ghi hộ (quản lý/admin → 403). Ghi mốc thực tế một lần; lặp lại → 200. Không kết thúc ca khi còn phiên IN_PROGRESS được giao. | Operation |
| BR-OPS-11 **[Đổi, D-22]** | Lễ tân và quản lý ghi `specialNote` qua Customer (`PATCH /api/pets/{id}`). Nhân viên phòng đọc ghi chú trong phiên của mình và báo nội dung cần cập nhật cho quầy. | Customer |
| BR-OPS-12 **[Đổi, D-22, D-26]** | Nhắc việc (`POST /api/service-sessions/{id}/notifications`): **chỉ quầy** (nhân viên và admin → 403); phiên WAITING; phân công đích còn hiệu lực. Mỗi lần gửi tạo một thông báo mới. Nhân viên chỉ đọc thông báo của mình (staff_id từ JWT) và đánh dấu đã đọc bằng `PATCH /api/me/notifications/{id}` `{ "isRead": true }` (lặp lại → 204). | Operation |
| BR-OPS-13 **[Đổi, D-25]** | OPS-22 trả nhóm theo `bookingId`, gồm cả phiên đã kết thúc, đối chiếu đủ tập bàn giao và loại nhóm đã có hóa đơn hiệu lực (Billing contract). **[Đổi, D-25]** Hàng chờ chỉ đọc phiên có `queue_closed_at` trống; nhóm đã có hóa đơn PAID, hoặc đã chốt mà không có dịch vụ hoàn thành, được đánh dấu đóng và không đọc lại. | Operation + Billing |
| BR-OPS-14 **[Đổi, D-26]** | WPF tải OPS-22 mỗi 15 giây, thông báo mỗi 30 giây (mặc định, cấu hình được), tạm dừng khi rời màn hình, bỏ nhịp nếu request trước chưa xong. Mỗi nhịp nhận 200 kèm dữ liệu. Thông báo trả từng trang (mặc định 50); phiên và ca cá nhân lọc theo `from`/`to`, mặc định 7 ngày trước đến 30 ngày sau, việc chưa xong luôn có mặt (D-18). | WPF + API |
| BR-OPS-15 **[Mới, D-06]** | Ghi phòng (tạo, sửa) chỉ quản lý. Tên phòng và loại phòng bắt buộc, trim, tối đa 100/50 ký tự; trùng tên → 409. Đổi `status` bị chặn (409) khi phòng còn phiên IN_PROGRESS hoặc WAITING chưa hết giờ dự kiến. | Operation |
| BR-OPS-16 **[Đổi, D-13]** | Hồ sơ nhân viên do quản lý/admin quản lý (quản lý chỉ với STAFF/RECEPTIONIST). `DELETE /api/staff/{id}` chuyển INACTIVE (204, lặp lại vẫn 204) và thu hồi token; trả 409 khi nhân viên còn phân công trên phiên WAITING/IN_PROGRESS, còn ca WORKING hoặc ca SCHEDULED từ hôm nay trở đi. PATCH `status = INACTIVE` theo cùng quy tắc. Họ tên, email, số di động Việt Nam và chức vụ phải hợp lệ khi tạo và khi sửa (400). Đổi `phone` thì số đăng nhập đổi theo (D-17). | Operation |
| BR-OPS-17 **[Mới, D-22]** | Phiên của nhân viên được giao (`GET /api/me/service-sessions`, `GET /api/service-sessions/{id}`) kèm `care`: `petName`, `species`, `weightKg`, `serviceName`, `specialNote` (chỉ đọc). Nhân viên không được giao hoặc đã bị thu hồi phân công → 403, không thấy `care`. `care` không có tên hay số điện thoại khách. Operation lấy dữ liệu qua `IBookingModule.GetDetailCareContextsAsync` (Booking ghép Customer và Resource), không gọi thẳng Customer. | Operation + Booking contract |

## 7. BILLING — Hóa đơn và thanh toán

| Mã | Quy tắc | Nơi thực thi |
|---|---|---|
| BR-BILL-01 | Chỉ lập hóa đơn cho booking COMPLETED. Mỗi booking tối đa một hóa đơn chưa CANCELLED; tạo lại trả hóa đơn hiện có (200), tạo mới trả 201, chưa đủ điều kiện → 409. | Billing + unique partial index |
| BR-BILL-02 **[Đổi, D-23]** | Lấy các dòng COMPLETED, snapshot `description` (tên dịch vụ) và `unit_price`. Mỗi dòng là một dịch vụ nên không lưu số lượng và thành tiền. Bỏ dòng CANCELLED và INTERRUPTED (dừng vì sự cố, D-24): lịch bị ngắt giữa chừng chỉ thu phí các dịch vụ đã COMPLETED; không có dòng COMPLETED → 409. | Billing + Booking/Resource contract |
| BR-BILL-03 **[Đổi, D-23]** | `unit_price ≥ 0` (DB CHECK). | Billing + DB |
| BR-BILL-04 | `subtotal` = tổng `unit_price` các dòng; `0 ≤ discount_amount ≤ subtotal`; `total_amount = subtotal − discount_amount` (DB CHECK). | Billing + DB |
| BR-BILL-05 **[Đổi, D-10, D-21]** | Giảm giá qua `PATCH /api/invoices/{id}` `{ discountAmount }`, lễ tân hoặc quản lý, chỉ hóa đơn UNPAID. Đặt lại cùng mức → kết quả cũ, không ghi. Mức sai → 422. Giảm hết tạm tính thì hóa đơn chuyển PAID ngay, không ghi Payment (D-16); booking vẫn COMPLETED (D-23). | Billing |
| BR-BILL-06 | Hóa đơn mới UNPAID. Không thu tiền cho hóa đơn không còn UNPAID hoặc đã có lần thu SUCCESS (409). Hóa đơn có tổng bằng 0 được đóng PAID ngay khi lập (D-16). | Billing |
| BR-BILL-07 | `amount > 0` và **bằng đúng** `total_amount`; `paymentMethod` chỉ CASH hoặc BANK_TRANSFER; `transactionReference` ≤ 255 ký tự. Sai → 422. | Billing |
| BR-BILL-08 **[Đổi, D-23]** | Ghi Payment SUCCESS và Invoice PAID (`paid_at`) trong một giao dịch; lỗi ghi tạm thời → 503 và hoàn tác cả lần thu. Booking không đổi trạng thái. | Billing |
| BR-BILL-09 **[Đổi, D-26]** | Chỉ thu khi hóa đơn UNPAID; gửi lại khi hóa đơn đã PAID → 409, không ghi thêm lần thu. `transactionReference` duy nhất khi có giá trị. | Billing + DB |
| BR-BILL-10 | Chi tiết hóa đơn trả dòng snapshot, mức giảm, tổng và các lần thu; danh sách lọc theo `bookingId`, `status`, thời gian, phân trang. | Billing query |

## 8. Contract liên module (cùng tiến trình)

| Contract | Thao tác chính | Bên gọi |
|---|---|---|
| `ICustomerAuthProfiles`, `IStaffAuthProfiles` | Đọc hồ sơ, trạng thái và `access_stamp` cho đăng nhập/xác thực token | Auth |
| `ICustomerModule` | `GetBookingCustomerAsync` (chủ–thú cưng, ACTIVE, loài, cân nặng), `GetBookingContactAsync`, `GetPetCareInfosAsync` (tên, loài, cân nặng, `specialNote`, không lọc trạng thái) | Booking |
| `IResourceModule` | `GetActiveServiceOptionsAsync` (giá, loài, khoảng cân), `GetServiceOptionDescriptionsAsync` | Booking, Billing |
| `IBookingModule` | `GetHandoffCandidateAsync`, `MarkSessionsCreatedAsync`, `SyncDetailStatusAsync` (nhận mã dòng, tự tìm lịch; ba hàm này nhận transaction của bên gọi), `GetBillableBookingAsync`, `GetDetailCareContextsAsync` (thú cưng, dịch vụ, ghi chú của dòng dịch vụ) | Operation, Billing |
| Operation | Nhóm phiên theo booking, khả dụng phòng/nhân viên | Quầy (HTTP) |
| Billing | Tra hóa đơn hiệu lực theo booking | Operation (OPS-22) |

Contract trả DTO tối thiểu, không trả entity/DbSet/IQueryable.

## 9. Ma trận quyền theo policy

| Policy | Role | Dùng cho |
|---|---|---|
| (ẩn danh) | — | Đăng nhập, kích hoạt (register), đặt lại mật khẩu bằng mã, đọc danh mục/dịch vụ/tùy chọn |
| `AuthenticatedAccount` | mọi tài khoản | Đăng xuất, tự đổi mật khẩu; đọc/sửa hồ sơ khách (service kiểm tra chủ sở hữu); đọc thú cưng; đọc một booking |
| `CustomerOnly` **[Mới, D-27]** | customer | Gợi ý dịch vụ bằng AI |
| `FrontDesk` / `CustomerManagement` | RECEPTIONIST, MANAGER | Khách hàng, thú cưng, cấp mã kích hoạt, booking, bàn giao/điều phối/báo sự cố phiên, phân công, nhắc việc, tra phòng/nhân viên, hóa đơn, giảm giá, thu tiền |
| `Manager` | MANAGER | Ghi danh mục/dịch vụ/tùy chọn, ghi phòng |
| `ManagerOrAdmin` | MANAGER, ADMIN | Nhân viên, tài khoản nhân viên, xem/tạo/hủy ca |
| `StaffOnly` | mọi tài khoản nhân sự | `/api/me/...` (ca, phiên, thông báo, hồ sơ của mình), PATCH ca (service chỉ cho chính nhân viên của ca), xem/PATCH phiên (service kiểm tra phân công) |

| Nhóm dữ liệu | Manager | Receptionist | Staff | Customer | Admin |
|---|---|---|---|---|---|
| Khách/thú cưng | Xem, tạo, sửa, ghi specialNote | Xem, tạo, sửa, ghi specialNote | Đọc `care` (kể cả specialNote) của phiên được giao | Hồ sơ mình (trừ status), xem thú cưng mình | — |
| Danh mục/dịch vụ | Quản lý | Xem | Xem | Xem | Xem |
| Booking | Toàn quyền quầy | Toàn quyền quầy | — | Xem booking của mình | — |
| Phòng | Quản lý + tra cứu | Xem, tra cứu | — | — | — |
| Nhân viên, ca | Quản lý (STAFF/RECEPTIONIST); xếp ca cho STAFF; xem/sửa hồ sơ mình | Tra rảnh/bận (chỉ STAFF); xem/sửa hồ sơ mình | Vào/kết thúc ca của mình (chỉ chính chủ), xem ca mình, xem/sửa hồ sơ mình | — | Quản lý mọi role; xếp ca cho STAFF; xem/sửa hồ sơ mình |
| Phiên, phân công | Toàn quyền điều phối, nhắc việc; chỉ phân công STAFF | Toàn quyền điều phối, nhắc việc; chỉ phân công STAFF | Xem, bắt đầu, hoàn tất phiên được giao; nhận thông báo (không gửi nhắc việc) | — | — |
| Mật khẩu | Tự đổi mật khẩu mình; đặt hộ STAFF/RECEPTIONIST | Tự đổi mật khẩu mình; cấp mã đặt lại cho khách | Tự đổi mật khẩu mình | Tự đổi mật khẩu mình | Tự đổi mật khẩu mình; đặt hộ mọi role |
| Hóa đơn | Tạo, giảm giá, thu, tra | Tạo, giảm giá, thu, tra | — | — | — |

## 10. Máy trạng thái

```mermaid
stateDiagram-v2
    direction LR
    state "Booking" as B {
        [*] --> PENDING: BOOK-01
        PENDING --> CONFIRMED: BOOK-06 confirmed
        CONFIRMED --> COMPLETED: BOOK-06 completed
        PENDING --> CANCELLED: BOOK-04
    }
```

```mermaid
stateDiagram-v2
    direction LR
    state "Phiên dịch vụ" as S {
        [*] --> WAITING: OPS-11
        WAITING --> IN_PROGRESS: OPS-18
        IN_PROGRESS --> COMPLETED: OPS-20
        WAITING --> INTERRUPTED: OPS-13 sự cố
        IN_PROGRESS --> INTERRUPTED: OPS-13 sự cố
    }
    state "Dòng booking (đồng bộ từ phiên)" as D {
        [*] --> ASSIGNED
        ASSIGNED --> WORKING: phiên IN_PROGRESS
        WORKING --> D_COMPLETED: phiên COMPLETED
        ASSIGNED --> D_INTERRUPTED: phiên INTERRUPTED
        WORKING --> D_INTERRUPTED: phiên INTERRUPTED
        ASSIGNED --> D_CANCELLED: BOOK-04 (booking PENDING)
    }
```

```mermaid
stateDiagram-v2
    direction LR
    state "Ca làm" as C {
        [*] --> SCHEDULED: OPS-05
        SCHEDULED --> WORKING: OPS-08 vào ca
        WORKING --> COMPLETED: OPS-08 kết thúc
        SCHEDULED --> CANCELLED: OPS-07
    }
    state "Hóa đơn / Thanh toán" as I {
        [*] --> UNPAID: BILL-01
        UNPAID --> PAID: BILL-03 (Payment SUCCESS)
    }
```

| Đối tượng | Từ | Điều kiện | Đến | UC |
|---|---|---|---|---|
| Booking | PENDING | Có dòng, mọi dòng ASSIGNED, tùy chọn còn ACTIVE; ghi check_in | CONFIRMED | BOOK-06 |
| Booking | CONFIRMED | Đủ tập bàn giao, mọi dòng kết thúc (COMPLETED/INTERRUPTED) | COMPLETED | BOOK-06 |
| Booking | PENDING | Chưa check-in | CANCELLED | BOOK-04 |
| Dòng | ASSIGNED | Booking PENDING bị hủy | CANCELLED | BOOK-04 |
| Dòng | ASSIGNED | Phiên bắt đầu / hoàn tất / dừng vì sự cố | WORKING / COMPLETED / INTERRUPTED | OPS-18/20/13 |
| Dòng | WORKING | Phiên hoàn tất / dừng vì sự cố | COMPLETED / INTERRUPTED | OPS-20/13 |
| Phiên | WAITING | Người được giao bắt đầu, phòng sẵn sàng | IN_PROGRESS | OPS-18 |
| Phiên | WAITING/IN_PROGRESS | Quầy hoặc người được giao báo sự cố có lý do | INTERRUPTED | OPS-13 |
| Phiên | IN_PROGRESS | Người được giao hoàn tất | COMPLETED | OPS-20 |
| Ca | SCHEDULED | Vào ca / hủy khi không còn phân công | WORKING / CANCELLED | OPS-08/07 |
| Ca | WORKING | Không còn phiên IN_PROGRESS | COMPLETED | OPS-08 |
| Phân công | hiệu lực | Đổi người / thu hồi (phiên INTERRUPTED vẫn giữ phân công) | đã thu hồi | OPS-15/16 |
| Thông báo | chưa đọc | Chủ thông báo đánh dấu | đã đọc | OPS-17 |
| Hóa đơn | UNPAID | Thu đủ tiền | PAID | BILL-03 |

## 11. Giao dịch, chống lặp, nhất quán

| Mã | Quy tắc |
|---|---|
| BR-TX-01 | Thao tác một module dùng transaction cục bộ của DbContext module. |
| BR-TX-02 **[Đổi, D-26]** | OPS-11: Booking contract chạy trong giao dịch của Operation; UNIQUE(booking_details_id); ghi phiên và mốc bàn giao chung một giao dịch; gửi lại đúng nhóm trả các phiên đã có. |
| BR-TX-03 | BILL-01: unique partial index chặn hóa đơn trùng khi tạo đồng thời; bên thua trả hóa đơn đã có. |
| BR-TX-04 **[Đổi, D-28]** | BILL-03: khóa hàng hóa đơn, kiểm tra UNPAID, rồi ghi Payment và Invoice PAID trong cùng giao dịch PostgreSQL. Hai lần thu cùng lúc: một lần 201, lần kia 409. |
| BR-TX-05 | Giao dịch liên module ở OPS-11, OPS-13/18/20, OPS-14/15 (phân công + thông báo), BILL-03: lỗi ở một bước hoàn tác toàn bộ. |
| BR-TX-06 | `updated_at` do ứng dụng cập nhật. |
| BR-TX-07 **[Mới, D-28]** | PATCH booking chạy cả ba phần trong một giao dịch; sửa số điện thoại nhân viên đổi cả số đăng nhập ở Auth trong cùng giao dịch. Thao tác ghi có kiểm tra trước (hóa đơn, lịch, phiên, phòng, ca, phân công, admin cuối cùng) khóa hàng gốc bằng `SELECT … FOR UPDATE` rồi mới đọc; không dùng khóa advisory. |

## 12. Mã phản hồi lỗi

| HTTP | Khi dùng | Ví dụ |
|---|---|---|
| 400 | Sai cấu trúc/validation, body PATCH rỗng, trường ngoài hợp đồng | Thiếu `serviceOptionIds`, gửi chung `roomId` và `status` |
| 401 | Chưa đăng nhập, token hết hạn hoặc đã bị thu hồi, đăng nhập sai | Token cũ sau logout |
| 403 | Đủ đăng nhập nhưng thiếu quyền/ownership | Nhân viên bắt đầu phiên không được giao; admin mở hóa đơn |
| 404 | Không tìm thấy, hoặc tài nguyên con không thuộc cha trên URL | Tùy chọn của dịch vụ khác |
| 409 | Sai trạng thái, trùng dữ liệu, xung đột khả dụng | Chốt booking còn phiên; trùng tên phòng |
| 422 | Dữ liệu đúng cấu trúc nhưng sai quy tắc tiền | Số tiền thu ≠ tổng phải thu; giảm giá > tạm tính |
| 429 | Vượt giới hạn tần suất đăng nhập, kích hoạt, đổi mật khẩu, gợi ý dịch vụ | > 30 lần đăng nhập/phút/IP |
| 503 | Kho dữ liệu tạm thời không phản hồi; giao dịch đã hoàn tác | Kiểm tra token khi DB mất kết nối; Gemini không phản hồi |

Lỗi trả ProblemDetails, không lộ stack trace, SQL, password, token, connection string.

## 13. Điểm còn mở / cần lưu ý

| Điểm | Hiện trạng | Đề xuất |
|---|---|---|
| `check_out` | Có cột và CHECK, chưa có luồng ghi | Bổ sung khi cần |
| Hóa đơn CANCELLED, PARTIALLY_PAID, Payment FAILED/REFUNDED | Có trong enum, chưa có luồng | Giữ cho mở rộng |
| Ca và phân công cũ của role không phải STAFF (D-22) | Không tự xóa; ca đã có vẫn xem được, phân công cũ vẫn chạy đến hết phiên | Rà soát và hủy tay nếu còn dữ liệu cũ |
| Quên kết thúc ca (D-22) | Chỉ chính chủ ghi được giờ ra ca; chưa có luồng quản lý đóng ca hộ | Thêm luồng đóng ca có ghi người đóng nếu thực tế cần |

## 14. Checklist trước khi merge

- Route dùng policy có tên; service kiểm tra lại role/ownership/phân công.
- Chuyển trạng thái nằm ở module sở hữu, từ chối transition sai.
- Tham chiếu logic xuyên module được xác minh qua contract trước khi ghi.
- Tiền dùng `decimal`/`numeric`; thời điểm client gửi là UTC.
- Timestamp server-owned không lấy từ client; `updated_at` được cập nhật.
- OPS-11, OPS-14, BILL-01, BILL-03 an toàn khi thử lại (OPS-17 gửi lại sẽ tạo thêm một thông báo, D-26).
- Thao tác ghi có kiểm tra trước thì khóa hàng gốc rồi mới đọc (D-28).
- PATCH: body rỗng → 400, trường `null` chỉ xóa trường được phép.
- Thêm cột/bảng thì cập nhật `02_ERD_v4.md`, migration mới và `docs/decisions.md` cùng PR.

## 15. Kịch bản end-to-end (E2E-01)

| Bước | UC | Kết quả kiểm chứng |
|---|---|---|
| 1 | CUS-06, OPS-21 | Quầy và nhân viên đăng nhập qua `POST /api/auth/login`; WPF mở màn hình theo role. |
| 2 | CUS-03/04, CUS-07, RES-02, BOOK-01 | Tạo khách, cấp mã kích hoạt, thêm thú cưng, chọn tùy chọn hợp loài/cân, tạo booking PENDING có giá snapshot. |
| 3 | BOOK-06, OPS-09/10/11 | Tiếp nhận → CONFIRMED, tra khả dụng, bàn giao trọn nhóm WAITING. |
| 4 | OPS-14, OPS-17, OPS-18/20 | Phân công có thông báo; nhân viên bắt đầu, hoàn tất; dòng đồng bộ; booking vẫn CONFIRMED. |
| 5 | OPS-22, BOOK-06, BILL-01 | Nhóm kết thúc → chốt COMPLETED → lập hóa đơn UNPAID (thử lại chỉ gửi BILL-01). |
| 6 | OPS-13, BOOK-06 | Dịch vụ không làm được vì sự cố: báo sự cố trên phiên (dòng INTERRUPTED, không tính tiền); booking đã check-in không hủy mà vẫn chốt COMPLETED. Mọi dòng INTERRUPTED thì không lập hóa đơn. |
| 7 | BILL-02/03/04 | Lễ tân hoặc quản lý giảm giá nếu có; thu đủ tiền; Payment SUCCESS và Invoice PAID cùng giao dịch, booking giữ COMPLETED; in biên nhận. |
