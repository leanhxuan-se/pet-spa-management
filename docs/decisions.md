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

---

Khi thêm một điểm lệch mới, ghi mục `D-xx` theo cùng khuôn: thiết kế gốc, cách làm hiện tại, lý do, kèm đánh đổi nếu có.
