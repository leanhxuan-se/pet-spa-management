# PET SPA MANAGEMENT — THIẾT KẾ CƠ SỞ DỮ LIỆU (ERD)

| | |
|---|---|
| **Mã tài liệu** | PETSPA-DB-02 |
| **Phiên bản** | 4.0 (thay bản 3.0 ngày 19/11/2026) |
| **Ngày cập nhật** | 30/12/2026 |
| **Phạm vi** | 6 schema (5 nghiệp vụ + `petspa_auth`), 17 bảng |
| **Nguồn đối chiếu** | Model snapshot EF Core của 6 DbContext, database sau khi chạy đủ migration, `docs/decisions.md` (D-01 → D-28) |
| **Nhóm thực hiện** | Lê Anh Xuân · Đỗ Hoàng Huy · Bùi Phạm Hồng Kha |

> Bản này mô tả **schema đang chạy** (sau toàn bộ migration hiện có), không còn là thiết kế đích. Những chỗ khác bản 3.0 được đánh dấu **[Đổi]** hoặc **[Mới]**, kèm mã quyết định D-xx nếu có. Khi tài liệu và migration khác nhau, migration là nguồn chuẩn.

## 1. Mục tiêu và phạm vi

- Một PostgreSQL database (Supabase), chia thành 6 schema: `customer`, `resource`, `booking`, `operation`, `billing` và **[Mới]** `petspa_auth` (D-05).
- Mỗi module có DbContext và lịch sử migration riêng, chỉ ghi dữ liệu trong schema của mình.
- FK vật lý chỉ nằm trong cùng schema. Tham chiếu qua schema là ID logic, được kiểm tra qua contract của module sở hữu trước khi ghi.
- **[Đổi] (D-01)** Thông tin đăng nhập không còn nằm trên `customer.customer` và `operation.staff`. Auth sở hữu bảng `petspa_auth.accounts`; hai bảng hồ sơ chỉ giữ `access_stamp` để thu hồi token khi hồ sơ đổi trạng thái.
- **[Đổi]** Hai FK vật lý qua schema từ `operation.service_session` sang `booking` (migration `LinkServiceSessionsToBookings`) không còn trong model; `booking_details_id` là tham chiếu logic. **[Đổi, D-23]** Đã bỏ cột `booking_id` của phiên; lịch được suy ra từ dòng dịch vụ.

> **Bảo mật.** WPF không kết nối thẳng PostgreSQL. Luồng chuẩn: WPF → ASP.NET Core API → EF Core/Npgsql → PostgreSQL. Connection string chỉ nằm ở cấu hình server.

## 2. Module và bảng sở hữu

| Module | Schema | Bảng | Vai trò |
|---|---|---|---|
| AUTH **[Mới]** | `petspa_auth` | accounts | Tài khoản đăng nhập của khách và nhân sự, khóa tạm, phiên bản token. |
| CUSTOMER | `customer` | customer, pet | Hồ sơ khách hàng và thú cưng. |
| RESOURCE | `resource` | category, service, service_options | Danh mục, dịch vụ, tùy chọn theo loài/cân nặng, giá, thời lượng. |
| BOOKING | `booking` | booking, booking_details | Lịch đặt, dòng dịch vụ, bản sao liên hệ, mốc và tập dòng bàn giao. |
| OPERATION | `operation` | room, staff, staff_shift, service_session, staff_assignment, staff_notification | Phòng, nhân sự, ca, phiên dịch vụ, phân công, thông báo in-app. |
| BILLING | `billing` | invoice, invoice_item, payment | Hóa đơn, dòng hóa đơn snapshot, lần thu tiền. |

## 3. Quy ước dữ liệu

- Tên bảng/cột snake_case. **Ngoại lệ:** khóa chính của `customer.customer` và `customer.pet` có tên cột `"Id"` (chữ hoa, cần đặt trong ngoặc kép khi viết SQL tay) vì migration Customer không map tên cột.
- Khóa chính `bigint` identity (PostgreSQL tự sinh).
- Tiền `numeric(18,2)` (VND); cân nặng, chiều cao `numeric(6,2)` (kg, cm); thời lượng `integer` phút.
- Ngày `date`, giờ ca `time`, thời điểm thực tế `timestamptz` (ghi UTC). `shift_date`, `start_time`, `end_time` của ca làm là giờ Việt Nam (UTC+7); khi so với mốc UTC của phiên, ứng dụng đổi qua `BusinessTime` (D-12).
- "Enum" là `varchar` + CHECK. Mọi cột enum đều có CHECK trong DB (D-14).
- `created_at`/`updated_at` có `DEFAULT now()` ở hầu hết bảng (trừ `billing.*`, nơi ứng dụng luôn ghi). Không có trigger; ứng dụng cập nhật `updated_at`.
- FK nội schema `ON DELETE RESTRICT`. Không hard-delete dữ liệu có lịch sử: hồ sơ/danh mục chuyển `INACTIVE`, booking/ca chuyển `CANCELLED`; phiên không hủy mà dừng ở `INTERRUPTED` khi có sự cố (D-24).
- Không lưu mật khẩu dạng rõ; chỉ `password_hash` trong `petspa_auth.accounts`.

## 4. Giá trị trạng thái (logical enum)

| Cột | Giá trị | Ràng buộc DB | Ghi chú |
|---|---|---|---|
| customer.status, pet.status | ACTIVE, INACTIVE | `ck_customer_status`, `ck_pet_status` | INACTIVE không dùng cho booking mới. |
| customer.gender, pet.gender | MALE, FEMALE, OTHER | `ck_customer_gender`, `ck_pet_gender` | Có thể NULL. |
| pet.species | DOG, CAT, CHICKEN, FISH, OTHER | `ck_pet_species` | Enum `Species` dùng chung. |
| category/service/service_options.status | ACTIVE, INACTIVE | `ck_*_status` | DELETE chuyển INACTIVE. |
| booking.status | PENDING, CONFIRMED, COMPLETED, CANCELLED | `ck_booking_status` | **[Đổi, D-23]** Đã bỏ CHECKED_IN và PAID; trạng thái thanh toán chỉ nằm ở hóa đơn. |
| booking_details.status | ASSIGNED, WORKING, COMPLETED, CANCELLED, INTERRUPTED | `ck_booking_details_status` | Đồng bộ từ phiên dịch vụ. CANCELLED chỉ khi hủy booking PENDING (và dữ liệu cũ); **[Mới, D-24]** INTERRUPTED: dừng vì sự cố, không tính tiền. |
| room.status | AVAILABLE, UNAVAILABLE, MAINTENANCE | `ck_room_status` | |
| staff.role | MANAGER, RECEPTIONIST, STAFF, ADMIN | `ck_staff_role` | |
| staff.status | ACTIVE, INACTIVE | `ck_staff_status` | |
| staff.gender | MALE, FEMALE, OTHER | `ck_staff_gender` | **[Đổi]** NOT NULL. |
| staff_shift.status | SCHEDULED, WORKING, COMPLETED, CANCELLED | `ck_staff_shift_status` | |
| service_session.status | WAITING, IN_PROGRESS, COMPLETED, CANCELLED, INTERRUPTED | `ck_service_session_status` | **[Đổi, D-24]** CANCELLED chỉ còn ở dữ liệu cũ; phiên dừng vì sự cố là INTERRUPTED. |
| staff_notification.type **[Mới]** | ASSIGNED, REASSIGNED, REMINDER | `ck_staff_notification_type` | Thay cho `event_key` của bản 3.0. |
| invoice.status | DRAFT, UNPAID, PARTIALLY_PAID, PAID, CANCELLED | `ck_invoice_status` | Luồng hiện tại chỉ dùng UNPAID → PAID; các giá trị còn lại để dành (D-15). |
| payment.payment_method | CASH, BANK_TRANSFER (CARD, E_WALLET chỉ cho dữ liệu cũ) | `ck_payment_method` | CHECK nhận cả bốn giá trị; API mới chỉ nhận CASH, BANK_TRANSFER (D-26). |
| payment.status | PENDING, SUCCESS, FAILED, REFUNDED | `ck_payment_status` | BILL-03 ghi SUCCESS; FAILED/REFUNDED để dành (D-15). |

## 5. ERD tổng thể

Đường liền (`--`) là FK vật lý trong cùng schema. Đường nét đứt (`..`) là tham chiếu logic qua contract (không có FK). Tên thực thể ghép `schema_bảng`.

```mermaid
erDiagram
    petspa_auth_accounts {
        bigint id PK
        bigint customer_id UK "logic -> customer.customer"
        bigint staff_id UK "logic -> operation.staff"
        varchar login_phone UK
        text password_hash
        boolean is_enabled
        bigint token_version
        int failed_login_count
        timestamptz locked_until_utc
        timestamptz last_login_at
    }
    customer_customer {
        bigint Id PK
        varchar fullname
        varchar phone UK
        varchar email UK
        varchar status
        uuid access_stamp
    }
    customer_pet {
        bigint Id PK
        bigint customer_id FK
        varchar name
        varchar species
        numeric weight
        numeric height
        text special_note
        varchar status
    }
    resource_category {
        bigint id PK
        varchar name UK
        varchar status
    }
    resource_service {
        bigint id PK
        bigint category_id FK
        varchar service_name
        varchar status
    }
    resource_service_options {
        bigint id PK
        bigint service_id FK
        varchar species
        numeric min_weight
        numeric max_weight
        int duration_minutes
        numeric unit_price
        varchar status
    }
    booking_booking {
        bigint id PK
        bigint customer_id "logic"
        bigint pet_id "logic"
        timestamptz booking_time
        timestamptz check_in
        varchar contact_name
        varchar contact_phone
        varchar status
        timestamptz sessions_created_at
        timestamptz cancelled_at
        bigint cancelled_by_account_id "logic"
    }
    booking_booking_details {
        bigint id PK
        bigint booking_id FK
        bigint service_options_id "logic"
        numeric unit_price
        varchar status
        timestamptz handed_off_at
    }
    operation_room {
        bigint id PK
        varchar room_name UK
        varchar room_type
        varchar status
    }
    operation_staff {
        bigint id PK
        varchar fullname
        varchar email UK
        varchar phone UK
        varchar role
        varchar position
        varchar status
        uuid access_stamp
    }
    operation_staff_shift {
        bigint id PK
        bigint staff_id FK
        date shift_date
        time start_time
        time end_time
        varchar status
        timestamptz started_at
        timestamptz finished_at
    }
    operation_service_session {
        bigint id PK
        bigint booking_details_id UK "logic"
        bigint room_id FK
        varchar status
        timestamptz expected_start_at
        timestamptz expected_finish_at
        timestamptz started_at
        timestamptz finished_at
        varchar incident_reason
        timestamptz interrupted_at
        bigint interrupted_by_account_id "logic"
        timestamptz queue_closed_at
    }
    operation_staff_assignment {
        bigint id PK
        bigint service_session_id FK
        bigint staff_id FK
        timestamptz assigned_at
        timestamptz revoked_at
        bigint replaced_by_assignment_id "logic, tự tham chiếu"
        bigint assigned_by_account_id "logic"
        bigint revoked_by_account_id "logic"
    }
    operation_staff_notification {
        bigint id PK
        bigint staff_assignment_id FK
        varchar type
        varchar title
        varchar message
        timestamptz read_at
    }
    billing_invoice {
        bigint id PK
        bigint booking_id "logic"
        numeric subtotal
        numeric discount_amount
        numeric total_amount
        varchar status
        timestamptz paid_at
    }
    billing_invoice_item {
        bigint id PK
        bigint invoice_id FK
        bigint booking_details_id "logic"
        text description
        numeric unit_price
    }
    billing_payment {
        bigint id PK
        bigint invoice_id FK
        numeric amount
        varchar payment_method
        varchar status
        varchar transaction_reference UK
        timestamptz paid_at
        bigint collected_by_account_id "logic"
    }

    customer_customer ||--o{ customer_pet : "sở hữu"
    resource_category ||--o{ resource_service : "gồm"
    resource_service ||--o{ resource_service_options : "có"
    booking_booking ||--|{ booking_booking_details : "gồm"
    operation_staff ||--o{ operation_staff_shift : "có ca"
    operation_room ||--o{ operation_service_session : "dùng"
    operation_service_session ||--o{ operation_staff_assignment : "được giao"
    operation_staff ||--o{ operation_staff_assignment : "nhận"
    operation_staff_assignment ||--o{ operation_staff_notification : "phát"
    billing_invoice ||--|{ billing_invoice_item : "gồm"
    billing_invoice ||--o{ billing_payment : "được thu"

    customer_customer |o..o| petspa_auth_accounts : "tài khoản khách"
    operation_staff |o..o| petspa_auth_accounts : "tài khoản nhân sự"
    customer_customer ||..o{ booking_booking : "customer_id"
    customer_pet ||..o{ booking_booking : "pet_id"
    resource_service_options ||..o{ booking_booking_details : "service_options_id"
    booking_booking_details ||..o| operation_service_session : "booking_details_id"
    booking_booking ||..o{ billing_invoice : "booking_id"
    booking_booking_details ||..o{ billing_invoice_item : "booking_details_id"
    operation_staff_assignment |o..o| operation_staff_assignment : "replaced_by"
```

## 6. Quan hệ và ranh giới module

### 6.1 FK vật lý (11 quan hệ, tất cả `ON DELETE RESTRICT`)

| Bảng cha | Bảng con | Bản số |
|---|---|---|
| customer.customer."Id" | customer.pet.customer_id | 1:N |
| resource.category.id | resource.service.category_id | 1:N |
| resource.service.id | resource.service_options.service_id | 1:N |
| booking.booking.id | booking.booking_details.booking_id | 1:N |
| operation.staff.id | operation.staff_shift.staff_id | 1:N |
| operation.room.id | operation.service_session.room_id | 1:N |
| operation.service_session.id | operation.staff_assignment.service_session_id | 1:N |
| operation.staff.id | operation.staff_assignment.staff_id | 1:N |
| operation.staff_assignment.id | operation.staff_notification.staff_assignment_id | 1:N |
| billing.invoice.id | billing.invoice_item.invoice_id | 1:N |
| billing.invoice.id | billing.payment.invoice_id | 1:N |

**[Đổi]** Bản 3.0 có FK tự tham chiếu `staff_assignment.replaces_assignment_id`. Code hiện lưu chiều ngược lại, `replaced_by_assignment_id` trên phân công cũ, và **không có FK/UNIQUE** cho cột này.

### 6.2 Tham chiếu logic qua schema

| Cột | Trỏ tới | Kiểm tra qua |
|---|---|---|
| petspa_auth.accounts.customer_id | customer.customer."Id" | `ICustomerAuthProfiles` (hồ sơ tồn tại, ACTIVE, `access_stamp`) |
| petspa_auth.accounts.staff_id | operation.staff.id | `IStaffAuthProfiles` |
| booking.booking.customer_id, pet_id | customer.customer, customer.pet | `ICustomerModule.GetBookingCustomerAsync`: thú cưng thuộc đúng khách, cả hai ACTIVE |
| booking.booking_details.service_options_id | resource.service_options.id | `IResourceModule.GetActiveServiceOptionsAsync`: option, service, category đều ACTIVE; lấy giá snapshot |
| operation.service_session.booking_details_id | booking.booking_details | `IBookingModule.GetHandoffCandidateAsync` (khóa booking, trả đúng tập dòng); `SyncDetailStatusAsync` nhận mã dòng và tự tìm lịch |
| billing.invoice.booking_id | booking.booking.id | `IBookingModule.GetBillableBookingAsync` (booking COMPLETED) |
| billing.invoice_item.booking_details_id | booking.booking_details.id | Chỉ để truy vết; mô tả và giá đã snapshot |
| booking.booking.cancelled_by_account_id, billing.payment.collected_by_account_id, operation.staff_assignment.assigned_by_account_id, revoked_by_account_id | petspa_auth.accounts.id | Lấy từ claim `account_id` của token đã xác thực, không nhận từ client; không FK, không gọi contract |

## 7. Từ điển dữ liệu

Ký hiệu: **NN** = NOT NULL, **D** = giá trị mặc định.

### 7.0 Schema `petspa_auth` **[Mới, D-01/D-05/D-08]**

#### petspa_auth.accounts

| Cột | Kiểu | Null / mặc định | Ý nghĩa / quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| customer_id | bigint | NULL | Hồ sơ khách. UNIQUE. |
| staff_id | bigint | NULL | Hồ sơ nhân sự. UNIQUE. |
| login_phone | varchar(30) | NN | Số đăng nhập, đã chuẩn hóa. UNIQUE. |
| password_hash | text | NN | Hash mật khẩu, nâng cấp hash khi đăng nhập nếu cần. |
| is_enabled | boolean | NN, D true | Tắt tài khoản tách khỏi trạng thái hồ sơ. |
| token_version | bigint | NN, D 0 | Tăng khi đăng xuất, đổi mật khẩu, tắt tài khoản → mọi token cũ hết hiệu lực (D-04). |
| failed_login_count | integer | NN, D 0 | Đếm lần sai liên tiếp (D-08). |
| locked_until_utc | timestamptz | NULL | Bị chặn đăng nhập mới tới thời điểm này (5 lần sai → 15 phút). |
| last_login_at | timestamptz | NULL | Lần đăng nhập thành công gần nhất. |
| created_at, updated_at | timestamptz | NN, D now() | |

Ràng buộc: `ck_accounts_profile` — đúng một trong hai `customer_id`/`staff_id` có giá trị và > 0.

### 7.1 Schema `customer`

#### customer.customer

| Cột | Kiểu | Null / mặc định | Ý nghĩa / quy tắc |
|---|---|---|---|
| "Id" | bigint identity | NN | PK. |
| fullname | varchar(150) | NN | Họ tên. |
| gender | varchar(20) | NULL | MALE/FEMALE/OTHER, `ck_customer_gender`. |
| date_of_birth | date | NULL | |
| email | varchar(255) | NULL | UNIQUE (`IX_customer_email`), cho phép nhiều NULL. |
| phone | varchar(30) | NN | UNIQUE (`IX_customer_phone`), chuẩn hóa trước khi lưu. |
| avatar_url | text | NULL | JSON trả về là `avatarUrl` (D-09). |
| note | text | NULL | |
| status | varchar(30) | NN, D 'ACTIVE' | ACTIVE/INACTIVE, `ck_customer_status`. |
| access_stamp **[Mới]** | uuid | NN | Đổi khi hồ sơ đổi trạng thái để thu hồi token (D-04). |
| created_at, updated_at | timestamptz | NN, D now() | |

**[Đổi]** Bỏ `password_hash`, `last_login_at` (chuyển sang `petspa_auth.accounts`).

#### customer.pet

| Cột | Kiểu | Null / mặc định | Ý nghĩa / quy tắc |
|---|---|---|---|
| "Id" | bigint identity | NN | PK. |
| customer_id | bigint | NN | FK → customer.customer."Id". INDEX. |
| name | varchar(100) | NN | |
| species | varchar(50) | NN | Giá trị enum `Species` dùng chung, `ck_pet_species`. |
| weight | numeric(6,2) | NULL | kg, `ck_pet_weight_positive` (> 0). |
| height | numeric(6,2) | NULL | cm, `ck_pet_height_positive` (> 0). |
| gender | varchar(20) | NULL | `ck_pet_gender`. |
| date_of_birth | date | NULL | Không sau hôm nay theo giờ Việt Nam (ứng dụng). |
| status | varchar(30) | NN, D 'ACTIVE' | ACTIVE/INACTIVE, `ck_pet_status`. |
| special_note | text | NULL | Chỉ lễ tân được ghi (BR-CUS-08). |
| created_at, updated_at | timestamptz | NN, D now() | |

### 7.2 Schema `resource`

#### resource.category

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| name | varchar(100) | NN | UNIQUE. |
| description | text | NULL | PATCH gửi `null` để xóa. |
| status | varchar(30) | NN, D 'ACTIVE' | `ck_category_status`. |
| created_at, updated_at | timestamptz | NN, D now() | |

#### resource.service

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| category_id | bigint | NN | FK → category.id. Index dùng chung với UNIQUE (category_id, service_name). |
| service_name | varchar(150) | NN | UNIQUE (category_id, service_name). |
| description | text | NULL | |
| status | varchar(30) | NN, D 'ACTIVE' | `ck_service_status`. |
| created_at, updated_at | timestamptz | NN, D now() | |

#### resource.service_options

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| service_id | bigint | NN | FK → service.id. INDEX. |
| species | varchar(50) | NN | Loài áp dụng. |
| min_weight, max_weight | numeric(6,2) | NULL | ≥ 0; `max_weight ≥ min_weight` khi cả hai có (`ck_service_options_weight_range`). |
| duration_minutes | integer | NN | > 0. |
| unit_price | numeric(18,2) | NN | ≥ 0, giá hiện hành. |
| status | varchar(30) | NN, D 'ACTIVE' | `ck_service_options_status`. |
| created_at, updated_at | timestamptz | NN, D now() | |

### 7.3 Schema `booking`

#### booking.booking

| Cột | Kiểu | Null / mặc định | Ý nghĩa / quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| customer_id | bigint | NN | Logic → customer. INDEX. |
| pet_id | bigint | NN | Logic → pet. INDEX. |
| booking_time | timestamptz | **NULL** (DB) | Giờ hẹn. API luôn yêu cầu, UTC, không ở quá khứ (dung sai 5 phút). INDEX. |
| check_in | timestamptz | NULL | Ghi một lần khi PENDING → CONFIRMED. |
| check_out | timestamptz | NULL | `ck_booking_check_out_order`: ≥ check_in. Chưa có luồng ghi, để dành (D-15). |
| note | text | NULL | |
| status | varchar(30) | NN, D 'PENDING' | `ck_booking_status`. INDEX. |
| contact_name **[Mới]** | varchar(150) | NULL | Bản sao họ tên khách lúc tạo lịch. |
| contact_phone **[Mới]** | varchar(30) | NULL | Bản sao điện thoại, dùng để tìm lịch. INDEX. |
| sessions_created_at **[Mới]** | timestamptz | NULL | Mốc bàn giao (OPS-11). |
| cancelled_at **[Mới]** | timestamptz | NULL | Ghi một lần khi hủy. |
| cancelled_by_account_id **[Mới]** | bigint | NULL | Tài khoản hủy lịch (logic). NULL với lịch hủy trước khi có cột. |
| created_at, updated_at | timestamptz | NN, D now() | |

**[Đổi, D-23]** Tập dòng đã bàn giao lưu ở `booking_details.handed_off_at` thay cho mảng `handed_off_detail_ids`; đã bỏ cờ `legacy_handoff_needs_review` và ràng buộc `ck_booking_handoff`.

#### booking.booking_details

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| booking_id | bigint | NN | FK → booking.id. INDEX. |
| service_options_id | bigint | NN | Logic → resource.service_options. |
| unit_price | numeric(18,2) | NN | Giá snapshot, ≥ 0. |
| status | varchar(30) | NN, D 'ASSIGNED' | `ck_booking_details_status`. |
| handed_off_at **[Mới, D-23]** | timestamptz | NULL | Mốc dòng được bàn giao (OPS-11), bằng `booking.sessions_created_at`. NULL khi chưa bàn giao. |

### 7.4 Schema `operation`

#### operation.room

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| room_name | varchar(100) | NN | UNIQUE. Trim, không rỗng. |
| room_type | varchar(50) | **NN** **[Đổi]** | Bắt buộc, trim, không rỗng. |
| status | varchar(30) | NN, D 'AVAILABLE' | `ck_room_status`. |
| created_at, updated_at | timestamptz | NN, D now() | |

#### operation.staff

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| fullname | varchar(150) | NN | |
| gender | varchar(20) | **NN** **[Đổi]** | `ck_staff_gender`. |
| date_of_birth, hired_date | date | NULL | |
| email | varchar(255) | NN | UNIQUE. |
| phone | varchar(30) | **NN** **[Đổi]** | UNIQUE. |
| role | varchar(30) | NN | `ck_staff_role`, dùng để phân quyền. |
| position | varchar(100) | NN | Chức danh, không dùng phân quyền. |
| avatar_url, note | text | NULL | `note` gửi `null` để xóa. |
| status | varchar(30) | NN, D 'ACTIVE' | `ck_staff_status`. |
| access_stamp **[Mới]** | uuid | NN | Đổi khi role/status đổi → thu hồi token. |
| created_at, updated_at | timestamptz | NN, D now() | |

**[Đổi]** Bỏ `password_hash`, `last_login_at` (chuyển sang `petspa_auth.accounts`).

#### operation.staff_shift

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| staff_id | bigint | NN | FK → staff.id. |
| shift_date | date | NN | Ngày theo giờ Việt Nam (D-12). |
| start_time, end_time | time | NN | Giờ Việt Nam. `ck_staff_shift_time_order`: end > start. |
| status | varchar(30) | NN, D 'SCHEDULED' | `ck_staff_shift_status`. |
| started_at, finished_at | timestamptz | NULL | Giờ thực tế, `finished_at ≥ started_at`. |
| created_at, updated_at | timestamptz | NN, D now() | |

INDEX: shift_date, (staff_id, shift_date).

#### operation.service_session

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| booking_details_id | bigint | NN | Logic → booking_details. **UNIQUE**: mỗi dòng tối đa một phiên. |
| room_id | bigint | NN | FK → room.id. INDEX. |
| status | varchar(30) | NN, D 'WAITING' | `ck_service_session_status`. INDEX. |
| expected_start_at, expected_finish_at | timestamptz | NULL | `expected_finish_at ≥ expected_start_at`. OPS-11 bắt buộc gửi cả hai. |
| started_at, finished_at | timestamptz | NULL | Ghi một lần; `finished_at ≥ started_at`. |
| incident_reason **[Mới, D-24]** | varchar(500) | NULL | Lý do sự cố khiến dịch vụ không thể thực hiện. |
| interrupted_at **[Mới, D-24]** | timestamptz | NULL | Thời điểm dừng vì sự cố. |
| interrupted_by_account_id **[Mới, D-24]** | bigint | NULL | Tài khoản báo sự cố (logic, không FK). |
| queue_closed_at **[Mới, D-25]** | timestamptz | NULL | Thời điểm phiên rời hẳn hàng chờ của quầy (OPS-22). Trống = còn trong hàng chờ. INDEX một phần `ix_service_session_open_queue` WHERE queue_closed_at IS NULL. |
| created_at, updated_at | timestamptz | NN, D now() | |

`ck_service_session_incident`: `(status = 'INTERRUPTED') = (incident_reason IS NOT NULL AND interrupted_at IS NOT NULL)`, tức phiên INTERRUPTED luôn có lý do và thời điểm dừng, phiên khác không mang dữ liệu sự cố.

#### operation.staff_assignment

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| service_session_id | bigint | NN | FK → service_session.id. |
| staff_id | bigint | NN | FK → staff.id. |
| assigned_at | timestamptz | NN, D now() | |
| revoked_at | timestamptz | NULL | Phân công còn hiệu lực khi revoked_at IS NULL (D-23 bỏ cột `is_active`). |
| replaced_by_assignment_id **[Đổi]** | bigint | NULL | Phân công mới thay thế bản ghi này (logic, không FK). |
| assigned_by_account_id **[Mới]** | bigint | NULL | Tài khoản giao việc (logic). |
| revoked_by_account_id **[Mới]** | bigint | NULL | Tài khoản thu hồi hoặc đổi người (logic). Phiên INTERRUPTED giữ nguyên phân công. |

UNIQUE (service_session_id, staff_id) WHERE revoked_at IS NULL. INDEX: service_session_id, staff_id.

#### operation.staff_notification **[Đổi cấu trúc]**

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| staff_assignment_id | bigint | NN | FK → staff_assignment.id. Người nhận suy ra từ phân công. |
| type | varchar(30) | NN | ASSIGNED / REASSIGNED / REMINDER. |
| title | varchar(200) | NN | Do server sinh. |
| message | varchar(1000) | NN | Do server sinh (mã phiên, tên phòng). |
| read_at | timestamptz | NULL | Đã đọc khi có giá trị (D-23 bỏ cột `is_read`). |
| created_at | timestamptz | NN, D now() | |

INDEX (staff_assignment_id, read_at). Bản 3.0 dùng `event_key` + UNIQUE(staff_assignment_id, event_key); code bỏ cả hai, chống trùng giao việc bằng logic ứng dụng; mỗi lần nhắc việc tạo một thông báo mới (D-26).

### 7.5 Schema `billing`

#### billing.invoice

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| booking_id | bigint | NN | Logic → booking. INDEX. |
| subtotal | numeric(18,2) | NN | Tổng unit_price các dòng. |
| discount_amount | numeric(18,2) | NN | 0 ≤ discount ≤ subtotal. |
| total_amount | numeric(18,2) | NN | `ck_invoice_totals`: **= subtotal − discount_amount** (DB bắt buộc). |
| status | varchar | NN | `ck_invoice_status`. INDEX. |
| paid_at | timestamptz | NULL | Ghi cùng Payment SUCCESS. |
| created_at, updated_at | timestamptz | NN | Ứng dụng ghi (không có default DB). INDEX created_at. |

UNIQUE `ux_invoice_active_booking` (booking_id) WHERE status <> 'CANCELLED'.

#### billing.invoice_item

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| invoice_id | bigint | NN | FK → invoice.id. INDEX. |
| booking_details_id | bigint | NN | Logic, truy vết nguồn. INDEX. |
| description | text | NN | Snapshot tên dịch vụ. |
| unit_price | numeric(18,2) | NN | `ck_invoice_item_unit_price`: ≥ 0. Mỗi dòng là một dịch vụ nên không lưu số lượng và thành tiền (D-23). |

#### billing.payment

| Cột | Kiểu | Null / mặc định | Quy tắc |
|---|---|---|---|
| id | bigint identity | NN | PK. |
| invoice_id | bigint | NN | FK → invoice.id. INDEX. |
| amount | numeric(18,2) | NN | `ck_payment_amount` > 0. |
| payment_method | varchar | NN | `ck_payment_method`. |
| status | varchar | NN | `ck_payment_status`. |
| transaction_reference | varchar | NULL | UNIQUE khi có giá trị (`ux_payment_transaction_reference`). |
| paid_at | timestamptz | NULL | |
| collected_by_account_id **[Mới]** | bigint | NULL | Tài khoản ghi nhận lần thu (logic). |
| created_at, updated_at | timestamptz | NN | Ứng dụng ghi. |

## 8. Index và constraint quan trọng

| Bảng | Index / constraint | Mục đích |
|---|---|---|
| petspa_auth.accounts | UNIQUE(login_phone), UNIQUE(customer_id), UNIQUE(staff_id), `ck_accounts_profile` | Một số đăng nhập, một tài khoản/hồ sơ. |
| customer.customer | UNIQUE(phone), UNIQUE(email), CHECK status/gender | Không trùng định danh. |
| customer.pet | INDEX(customer_id), CHECK weight/height > 0, CHECK status/species/gender | |
| resource.* | UNIQUE(category.name), UNIQUE(service.category_id, service_name), CHECK status, CHECK option | |
| booking.booking | INDEX booking_time, contact_phone, customer_id, pet_id, status; CHECK status, check_out | Lọc/tìm lịch ở quầy. |
| booking.booking_details | INDEX(booking_id), CHECK status, unit_price | |
| operation.room | UNIQUE(room_name), CHECK status | |
| operation.staff | UNIQUE(email), UNIQUE(phone), CHECK role/status/gender | |
| operation.staff_shift | INDEX(staff_id, shift_date), CHECK time order, status | |
| operation.service_session | UNIQUE(booking_details_id), INDEX room_id, status; CHECK thời gian, sự cố | Chống phiên trùng, gom nhóm, tra phòng. |
| operation.staff_assignment | UNIQUE(session, staff) WHERE revoked_at IS NULL | Chống phân công trùng. |
| operation.staff_notification | CHECK type | Loại thông báo hợp lệ. |
| billing.invoice | UNIQUE(booking_id) WHERE status <> 'CANCELLED', CHECK totals | Một hóa đơn hiệu lực/booking. |
| billing.payment | UNIQUE(transaction_reference) khi có giá trị | Một mã giao dịch chỉ dùng cho một lần thu. |

**Chưa có trong DB (chỉ kiểm tra ở ứng dụng):** INDEX(service_options_id) của `booking_details` (bản 3.0 có liệt kê); FK/UNIQUE của `staff_assignment.replaced_by_assignment_id`.

## 9. Migration hiện có

| Module | Migration |
|---|---|
| Auth | InitialAuth, AddAccountTimestamps, AddAccountLockout |
| Customer | InitialCustomer, AddCustomerPetStatusChecks |
| Resource | InitialResource, DropRedundantIndexes |
| Booking | InitialBooking, AddBookingCancelledBy, RemoveRedundantColumns, ServiceIncident |
| Operation | InitialOperation, NormalizeStaffNotificationAssignment, LinkServiceSessionsToBookings, AddAssignmentActors, RemoveRedundantColumns, ServiceIncident, CloseSessionQueue, RemoveIdempotencyKey |
| Billing | InitialBilling, CompleteBilling, AddPaymentCollectedBy, RemoveRedundantColumns, RemoveIdempotencyKey |

Quy tắc: không sửa migration đã dùng chung; thay đổi schema mới phải tạo migration mới và cập nhật tài liệu này cùng PR.

## 10. Tóm tắt khác biệt so với bản 3.0

| # | Bản 3.0 (19/11) | Hiện tại |
|---|---|---|
| 1 | 5 schema, 16 bảng | 6 schema, 17 bảng (thêm `petspa_auth.accounts`) |
| 2 | Credential trên `customer` và `staff` | Chuyển sang `petspa_auth.accounts`; hồ sơ có `access_stamp` |
| 3 | booking: contact, sessions_created_at, cancelled_at là "đề xuất" | Đã có; tập dòng bàn giao lưu ở `booking_details.handed_off_at` (D-23) |
| 4 | booking.status thiếu PAID, còn CHECKED_IN | 4 trạng thái, bỏ CHECKED_IN và PAID (D-23) |
| 5 | service_session có FK qua schema | Chỉ còn tham chiếu logic |
| 6 | staff_assignment.replaces_assignment_id (FK, UNIQUE) | `revoked_at` + `replaced_by_assignment_id` (không FK) |
| 7 | staff_notification: event_key, read_at | type, title, message, read_at |
| 8 | invoice.finalized_at | Bỏ hẳn (D-23); CHECK total = subtotal − discount ở DB |
| 9 | payment.idempotency_key là đề xuất | Đã bỏ (D-26) |
| 10 | room_type, staff.phone, staff.gender cho phép NULL | NOT NULL |
