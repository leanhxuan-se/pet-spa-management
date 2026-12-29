# PetSpa: Cơ sở dữ liệu

| | |
|---|---|
| **Hệ quản trị** | PostgreSQL 17 |
| **Quy mô** | 6 schema, 17 bảng nghiệp vụ |
| **Nhóm** | Lê Anh Xuân · Đỗ Hoàng Huy · Bùi Phạm Hồng Kha |
| **Phiên bản** | 0.1 (bản nháp chờ duyệt), 25/12/2026 |
| **Nguồn chuẩn** | Mô hình EF Core và migration trong `src/PetSpa.Modules` |

## 1. Tổng quan

| Schema | Bảng | Nội dung |
|---|---|---|
| `petspa_auth` | `accounts` | Tài khoản đăng nhập |
| `customer` | `customer`, `pet` | Khách hàng, thú cưng |
| `resource` | `category`, `service`, `service_options` | Danh mục, dịch vụ, giá |
| `booking` | `booking`, `booking_details` | Lịch hẹn |
| `operation` | `room`, `staff`, `staff_shift`, `service_session`, `staff_assignment`, `staff_notification` | Vận hành |
| `billing` | `invoice`, `invoice_item`, `payment` | Hóa đơn, thanh toán |

**Nguyên tắc thiết kế**
- Mỗi module sở hữu một schema và chỉ ghi vào schema đó.
- Khóa ngoại vật lý chỉ nằm trong cùng schema. Tham chiếu qua schema là **ID logic**, ứng dụng kiểm tra trước khi ghi.
- Giá và tên dịch vụ được **chụp lại** (snapshot) vào lịch hẹn và hóa đơn.
- Không xóa cứng dữ liệu có lịch sử; dùng trạng thái.

## 2. Sơ đồ quan hệ

Đường liền: khóa ngoại. Đường đứt: tham chiếu logic.

```mermaid
erDiagram
    customer ||--o{ pet : "sở hữu"
    category ||--o{ service : "gồm"
    service ||--o{ service_options : "có"
    booking ||--|{ booking_details : "gồm"
    staff ||--o{ staff_shift : "có ca"
    room ||--o{ service_session : "dùng"
    service_session ||--o{ staff_assignment : "được giao"
    staff ||--o{ staff_assignment : "nhận"
    staff_assignment ||--o{ staff_notification : "phát"
    invoice ||--|{ invoice_item : "gồm"
    invoice ||--o{ payment : "được thu"

    customer |o..o| accounts : "đăng nhập"
    staff |o..o| accounts : "đăng nhập"
    customer ||..o{ booking : "đặt"
    pet ||..o{ booking : "được chăm sóc"
    service_options ||..o{ booking_details : "được chọn"
    booking_details ||..o| service_session : "thực hiện"
    booking ||..o{ invoice : "lập"
    booking_details ||..o{ invoice_item : "tính tiền"
```

## 3. Quy ước

| Loại | Quy ước |
|---|---|
| Khóa chính | `id bigint` tự tăng (`customer`, `pet` dùng `"Id"`, phải đặt trong ngoặc kép) |
| Tiền | `numeric(18,2)`, đơn vị VND |
| Cân nặng, chiều cao | `numeric(6,2)`, kg và cm |
| Thời điểm | `timestamptz`, ghi UTC |
| Ca làm | `date` và `time`, giờ Việt Nam (UTC+7) |
| Trạng thái | `varchar` kèm `CHECK` |
| Khóa ngoại | `ON DELETE RESTRICT` |

## 4. Từ điển dữ liệu

Ký hiệu: **PK** khóa chính, **FK** khóa ngoại, **UQ** duy nhất, **NN** bắt buộc, **→** tham chiếu logic.
Cột `created_at`, `updated_at` (`timestamptz`, NN) không lặp lại trong bảng dưới; chúng có ở mọi bảng trừ `booking_details`, `staff_assignment`, `invoice_item`; `staff_notification` chỉ có `created_at`.

### 4.1. `petspa_auth.accounts`

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| login_phone | varchar(30) | NN, UQ | Số đăng nhập |
| password_hash | text | NN | Mật khẩu đã băm |
| customer_id | bigint | UQ, → customer | Tài khoản khách |
| staff_id | bigint | UQ, → staff | Tài khoản nhân sự |
| is_enabled | boolean | NN, mặc định true | Cho phép đăng nhập |
| token_version | bigint | NN, mặc định 0 | Tăng để thu hồi token cũ |
| failed_login_count | integer | NN, mặc định 0 | Số lần sai liên tiếp |
| locked_until_utc | timestamptz | | Khóa tạm đến thời điểm |
| last_login_at | timestamptz | | Lần đăng nhập cuối |

Ràng buộc: đúng một trong hai `customer_id`, `staff_id` có giá trị.

### 4.2. Schema `customer`

**customer**

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| Id | bigint | PK | |
| fullname | varchar(150) | NN | Họ tên |
| phone | varchar(30) | NN, UQ | Số điện thoại |
| email | varchar(255) | UQ | |
| gender | varchar(20) | MALE, FEMALE, OTHER | Giới tính |
| date_of_birth | date | | Ngày sinh |
| avatar_url, note | text | | Ảnh, ghi chú |
| status | varchar(30) | NN: ACTIVE, INACTIVE | |
| access_stamp | uuid | NN | Đổi để thu hồi token |

**pet**

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| Id | bigint | PK | |
| customer_id | bigint | NN, FK customer | Chủ nuôi |
| name | varchar(100) | NN | Tên |
| species | varchar(50) | NN: DOG, CAT, CHICKEN, FISH, OTHER | Loài |
| weight, height | numeric(6,2) | > 0 | Cân nặng, chiều cao |
| gender | varchar(20) | MALE, FEMALE, OTHER | |
| date_of_birth | date | | |
| special_note | text | | Lưu ý khi chăm sóc |
| status | varchar(30) | NN: ACTIVE, INACTIVE | |

### 4.3. Schema `resource`

**category**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK |
| name | varchar(100) | NN, UQ |
| description | text | |
| status | varchar(30) | NN: ACTIVE, INACTIVE |

**service**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK |
| category_id | bigint | NN, FK category |
| service_name | varchar(150) | NN, UQ trong cùng category |
| description | text | |
| status | varchar(30) | NN: ACTIVE, INACTIVE |

**service_options**: biến thể theo loài và cân nặng

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| service_id | bigint | NN, FK service | |
| species | varchar(50) | NN | Loài áp dụng |
| min_weight, max_weight | numeric(6,2) | ≥ 0, max ≥ min | Khoảng cân nặng |
| duration_minutes | integer | NN, > 0 | Thời lượng |
| unit_price | numeric(18,2) | NN, ≥ 0 | Giá hiện hành |
| status | varchar(30) | NN: ACTIVE, INACTIVE | |

### 4.4. Schema `booking`

**booking**

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| customer_id | bigint | NN, → customer | Khách |
| pet_id | bigint | NN, → pet | Thú cưng |
| booking_time | timestamptz | | Giờ hẹn |
| check_in, check_out | timestamptz | check_out ≥ check_in | Giờ nhận, trả |
| contact_name | varchar(150) | | Tên liên hệ lúc đặt |
| contact_phone | varchar(30) | | Số liên hệ lúc đặt |
| note | text | | |
| status | varchar(30) | NN: PENDING, CONFIRMED, COMPLETED, CANCELLED | |
| sessions_created_at | timestamptz | | Giờ bàn giao cho vận hành |
| cancelled_at | timestamptz | | Giờ hủy |
| cancelled_by_account_id | bigint | → accounts | Người hủy |

**booking_details**: một dòng là một dịch vụ

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| booking_id | bigint | NN, FK booking | |
| service_options_id | bigint | NN, → service_options | Tùy chọn đã chọn |
| unit_price | numeric(18,2) | NN, ≥ 0 | Giá tại lúc đặt |
| status | varchar(30) | NN: ASSIGNED, WORKING, COMPLETED, CANCELLED, INTERRUPTED | |
| handed_off_at | timestamptz | | Giờ bàn giao dòng |

### 4.5. Schema `operation`

**room**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK |
| room_name | varchar(100) | NN, UQ |
| room_type | varchar(50) | NN |
| status | varchar(30) | NN: AVAILABLE, UNAVAILABLE, MAINTENANCE |

**staff**

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| fullname | varchar(150) | NN | |
| gender | varchar(20) | NN: MALE, FEMALE, OTHER | |
| date_of_birth, hired_date | date | | Ngày sinh, vào làm |
| email | varchar(255) | NN, UQ | |
| phone | varchar(30) | NN, UQ | |
| role | varchar(30) | NN: MANAGER, RECEPTIONIST, STAFF, ADMIN | Dùng phân quyền |
| position | varchar(100) | NN | Chức danh |
| avatar_url, note | text | | |
| status | varchar(30) | NN: ACTIVE, INACTIVE | |
| access_stamp | uuid | NN | Đổi để thu hồi token |

**staff_shift**

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| staff_id | bigint | NN, FK staff | |
| shift_date | date | NN | Ngày làm |
| start_time, end_time | time | NN, end > start | Giờ theo lịch |
| started_at, finished_at | timestamptz | finished ≥ started | Giờ thực tế |
| status | varchar(30) | NN: SCHEDULED, WORKING, COMPLETED, CANCELLED | |

**service_session**: việc thực hiện một dòng dịch vụ

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| booking_details_id | bigint | NN, UQ, → booking_details | |
| room_id | bigint | NN, FK room | |
| status | varchar(30) | NN: WAITING, IN_PROGRESS, COMPLETED, CANCELLED, INTERRUPTED | |
| expected_start_at, expected_finish_at | timestamptz | finish ≥ start | Giờ dự kiến |
| started_at, finished_at | timestamptz | finish ≥ start | Giờ thực tế |
| incident_reason | varchar(500) | Bắt buộc khi INTERRUPTED | Lý do sự cố |
| interrupted_at | timestamptz | Bắt buộc khi INTERRUPTED | Giờ dừng |
| interrupted_by_account_id | bigint | → accounts | Người báo |
| queue_closed_at | timestamptz | | Đã rời hàng chờ của quầy |

**staff_assignment**

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| service_session_id | bigint | NN, FK service_session | |
| staff_id | bigint | NN, FK staff | |
| assigned_at | timestamptz | NN | Giờ giao |
| revoked_at | timestamptz | NULL là còn hiệu lực | Giờ thu hồi |
| assigned_by_account_id, revoked_by_account_id | bigint | → accounts | Người giao, thu hồi |
| replaced_by_assignment_id | bigint | → staff_assignment | Phân công thay thế |

UQ (`service_session_id`, `staff_id`) với phân công còn hiệu lực.

**staff_notification**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK |
| staff_assignment_id | bigint | NN, FK staff_assignment |
| type | varchar(30) | NN: ASSIGNED, REASSIGNED, REMINDER |
| title | varchar(200) | NN |
| message | varchar(1000) | NN |
| read_at | timestamptz | NULL là chưa đọc |

### 4.6. Schema `billing`

**invoice**

| Cột | Kiểu | Ràng buộc | Ý nghĩa |
|---|---|---|---|
| id | bigint | PK | |
| booking_id | bigint | NN, → booking | |
| subtotal | numeric(18,2) | NN | Tạm tính |
| discount_amount | numeric(18,2) | NN, 0 đến subtotal | Giảm giá |
| total_amount | numeric(18,2) | NN, = subtotal − discount | Phải thu |
| status | varchar | NN: DRAFT, UNPAID, PARTIALLY_PAID, PAID, CANCELLED | |
| paid_at | timestamptz | | Giờ thanh toán đủ |

Mỗi lịch hẹn có tối đa một hóa đơn chưa hủy.

**invoice_item**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK |
| invoice_id | bigint | NN, FK invoice |
| booking_details_id | bigint | NN, → booking_details |
| description | text | NN |
| unit_price | numeric(18,2) | NN, ≥ 0 |

**payment**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK |
| invoice_id | bigint | NN, FK invoice |
| amount | numeric(18,2) | NN, > 0 |
| payment_method | varchar | NN: CASH, BANK_TRANSFER, CARD, E_WALLET |
| status | varchar | NN: PENDING, SUCCESS, FAILED, REFUNDED |
| transaction_reference | varchar | UQ khi có giá trị |
| paid_at | timestamptz | |
| collected_by_account_id | bigint | → accounts |

## 5. Vòng đời trạng thái

| Đối tượng | Luồng |
|---|---|
| booking | PENDING → CONFIRMED → COMPLETED; PENDING → CANCELLED |
| service_session | WAITING → IN_PROGRESS → COMPLETED; WAITING hoặc IN_PROGRESS → INTERRUPTED |
| staff_shift | SCHEDULED → WORKING → COMPLETED; SCHEDULED → CANCELLED |
| invoice | UNPAID → PAID |

Chưa có luồng ghi (để dành): hóa đơn DRAFT, PARTIALLY_PAID, CANCELLED; thanh toán PENDING, FAILED, REFUNDED; `booking.check_out`. API hiện chỉ nhận CASH và BANK_TRANSFER.

## 6. Script tạo CSDL

### 6.1. Cách chạy

Chạy **một trong hai cách**, không chạy cả hai trên cùng database.

**Cách A: script SQL (database trống).** Tạo database, lưu khối SQL ở mục 6.3 thành `create-database.sql`, rồi chạy:

```powershell
psql -h 127.0.0.1 -U postgres -c "CREATE DATABASE petspa"
```

```powershell
$env:PGCLIENTENCODING = 'UTF8'; psql -h 127.0.0.1 -U postgres -d petspa -v ON_ERROR_STOP=1 -f create-database.sql
```

Với Supabase hoặc pgAdmin, dán khối SQL vào trình soạn thảo và chạy.

**Cách B: EF Core migration** (cách dự án đang dùng). Xem [README](../README.md#khởi-tạo-cơ-sở-dữ-liệu).

Script ghi sẵn lịch sử migration, nên sau cách A vẫn dùng được cách B cho các thay đổi về sau.

### 6.2. Kiểm tra và dữ liệu mẫu

```sql
SELECT table_schema, count(*)
FROM information_schema.tables
WHERE table_schema IN ('petspa_auth', 'customer', 'resource', 'booking', 'operation', 'billing')
  AND table_name <> '__EFMigrationsHistory'
GROUP BY table_schema
ORDER BY table_schema;
```

Kết quả đúng: billing 3, booking 2, customer 2, operation 6, petspa_auth 1, resource 3.

Dữ liệu mẫu (chỉ cho môi trường thử nghiệm): [seed-test-data.sql](../tests/sql/seed-test-data.sql).

### 6.3. Script

```sql
-- PetSpa: tạo toàn bộ cấu trúc CSDL trên một database PostgreSQL trống.
BEGIN;

CREATE SCHEMA IF NOT EXISTS petspa_auth;
CREATE SCHEMA IF NOT EXISTS customer;
CREATE SCHEMA IF NOT EXISTS resource;
CREATE SCHEMA IF NOT EXISTS booking;
CREATE SCHEMA IF NOT EXISTS operation;
CREATE SCHEMA IF NOT EXISTS billing;

-- ============================================================
-- 1. Schema petspa_auth
-- ============================================================

CREATE TABLE petspa_auth.accounts (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    login_phone character varying(30) NOT NULL,
    password_hash text NOT NULL,
    customer_id bigint,
    staff_id bigint,
    is_enabled boolean NOT NULL DEFAULT TRUE,
    token_version bigint NOT NULL DEFAULT 0,
    locked_until_utc timestamp with time zone,
    failed_login_count integer NOT NULL DEFAULT 0,
    created_at timestamp with time zone NOT NULL DEFAULT (now()),
    updated_at timestamp with time zone NOT NULL DEFAULT (now()),
    last_login_at timestamp with time zone,
    CONSTRAINT "PK_accounts" PRIMARY KEY (id),
    CONSTRAINT ck_accounts_profile CHECK ((customer_id IS NOT NULL AND customer_id > 0 AND staff_id IS NULL) OR (staff_id IS NOT NULL AND staff_id > 0 AND customer_id IS NULL))
);

CREATE UNIQUE INDEX "IX_accounts_customer_id" ON petspa_auth.accounts (customer_id);
CREATE UNIQUE INDEX "IX_accounts_login_phone" ON petspa_auth.accounts (login_phone);
CREATE UNIQUE INDEX "IX_accounts_staff_id" ON petspa_auth.accounts (staff_id);

-- ============================================================
-- 2. Schema customer
-- ============================================================

CREATE TABLE customer.customer (
    "Id" bigint GENERATED BY DEFAULT AS IDENTITY,
    fullname character varying(150) NOT NULL,
    gender character varying(20),
    date_of_birth date,
    email character varying(255),
    phone character varying(30) NOT NULL,
    avatar_url text,
    note text,
    status character varying(30) NOT NULL DEFAULT 'ACTIVE',
    access_stamp uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
    created_at timestamp with time zone NOT NULL DEFAULT (now()),
    updated_at timestamp with time zone NOT NULL DEFAULT (now()),
    CONSTRAINT "PK_customer" PRIMARY KEY ("Id"),
    CONSTRAINT ck_customer_gender CHECK (gender IN ('MALE', 'FEMALE', 'OTHER')),
    CONSTRAINT ck_customer_status CHECK (status IN ('ACTIVE', 'INACTIVE'))
);

CREATE TABLE customer.pet (
    "Id" bigint GENERATED BY DEFAULT AS IDENTITY,
    customer_id bigint NOT NULL,
    name character varying(100) NOT NULL,
    species character varying(50) NOT NULL,
    weight numeric(6,2),
    height numeric(6,2),
    gender character varying(20),
    date_of_birth date,
    status character varying(30) NOT NULL DEFAULT 'ACTIVE',
    special_note text,
    created_at timestamp with time zone NOT NULL DEFAULT (now()),
    updated_at timestamp with time zone NOT NULL DEFAULT (now()),
    CONSTRAINT "PK_pet" PRIMARY KEY ("Id"),
    CONSTRAINT ck_pet_gender CHECK (gender IN ('MALE', 'FEMALE', 'OTHER')),
    CONSTRAINT ck_pet_height_positive CHECK (height > 0),
    CONSTRAINT ck_pet_species CHECK (species IN ('DOG', 'CAT', 'CHICKEN', 'FISH', 'OTHER')),
    CONSTRAINT ck_pet_status CHECK (status IN ('ACTIVE', 'INACTIVE')),
    CONSTRAINT ck_pet_weight_positive CHECK (weight > 0),
    CONSTRAINT fk_pet_customer FOREIGN KEY (customer_id) REFERENCES customer.customer ("Id") ON DELETE RESTRICT
);

CREATE UNIQUE INDEX "IX_customer_email" ON customer.customer (email);
CREATE UNIQUE INDEX "IX_customer_phone" ON customer.customer (phone);
CREATE INDEX "IX_pet_customer_id" ON customer.pet (customer_id);

-- ============================================================
-- 3. Schema resource
-- ============================================================

CREATE TABLE resource.category (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    name character varying(100) NOT NULL,
    description text,
    status character varying(30) NOT NULL DEFAULT 'ACTIVE',
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    updated_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_category" PRIMARY KEY (id),
    CONSTRAINT ck_category_status CHECK (status IN ('ACTIVE', 'INACTIVE'))
);

CREATE TABLE resource.service (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    category_id bigint NOT NULL,
    service_name character varying(150) NOT NULL,
    description text,
    status character varying(30) NOT NULL DEFAULT 'ACTIVE',
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    updated_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_service" PRIMARY KEY (id),
    CONSTRAINT ck_service_status CHECK (status IN ('ACTIVE', 'INACTIVE')),
    CONSTRAINT fk_service_category FOREIGN KEY (category_id) REFERENCES resource.category (id) ON DELETE RESTRICT
);

CREATE TABLE resource.service_options (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    service_id bigint NOT NULL,
    species character varying(50) NOT NULL,
    min_weight numeric(6,2),
    max_weight numeric(6,2),
    duration_minutes integer NOT NULL,
    unit_price numeric(18,2) NOT NULL,
    status character varying(30) NOT NULL DEFAULT 'ACTIVE',
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    updated_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_service_options" PRIMARY KEY (id),
    CONSTRAINT ck_service_options_duration CHECK (duration_minutes > 0),
    CONSTRAINT ck_service_options_max_weight CHECK (max_weight >= 0),
    CONSTRAINT ck_service_options_min_weight CHECK (min_weight >= 0),
    CONSTRAINT ck_service_options_status CHECK (status IN ('ACTIVE', 'INACTIVE')),
    CONSTRAINT ck_service_options_unit_price CHECK (unit_price >= 0),
    CONSTRAINT ck_service_options_weight_range CHECK (min_weight IS NULL OR max_weight IS NULL OR max_weight >= min_weight),
    CONSTRAINT fk_service_option_service FOREIGN KEY (service_id) REFERENCES resource.service (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX "IX_category_name" ON resource.category (name);
CREATE UNIQUE INDEX "IX_service_category_id_service_name" ON resource.service (category_id, service_name);
CREATE INDEX "IX_service_options_service_id" ON resource.service_options (service_id);

-- ============================================================
-- 4. Schema booking
-- ============================================================

CREATE TABLE booking.booking (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    customer_id bigint NOT NULL,
    pet_id bigint NOT NULL,
    booking_time timestamp with time zone,
    check_in timestamp with time zone,
    check_out timestamp with time zone,
    contact_name character varying(150),
    contact_phone character varying(30),
    sessions_created_at timestamp with time zone,
    cancelled_at timestamp with time zone,
    cancelled_by_account_id bigint,
    note text,
    status character varying(30) NOT NULL DEFAULT 'PENDING',
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    updated_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_booking" PRIMARY KEY (id),
    CONSTRAINT ck_booking_check_out_order CHECK (check_out IS NULL OR check_in IS NULL OR check_out >= check_in),
    CONSTRAINT ck_booking_status CHECK (status IN ('PENDING', 'CONFIRMED', 'COMPLETED', 'CANCELLED'))
);

CREATE TABLE booking.booking_details (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    booking_id bigint NOT NULL,
    service_options_id bigint NOT NULL,
    unit_price numeric(18,2) NOT NULL,
    status character varying(30) NOT NULL DEFAULT 'ASSIGNED',
    handed_off_at timestamp with time zone,
    CONSTRAINT "PK_booking_details" PRIMARY KEY (id),
    CONSTRAINT ck_booking_details_status CHECK (status IN ('ASSIGNED', 'WORKING', 'COMPLETED', 'CANCELLED', 'INTERRUPTED')),
    CONSTRAINT ck_booking_details_unit_price CHECK (unit_price >= 0),
    CONSTRAINT fk_booking_detail_booking FOREIGN KEY (booking_id) REFERENCES booking.booking (id) ON DELETE RESTRICT
);

CREATE INDEX "IX_booking_booking_time" ON booking.booking (booking_time);
CREATE INDEX "IX_booking_contact_phone" ON booking.booking (contact_phone);
CREATE INDEX "IX_booking_customer_id" ON booking.booking (customer_id);
CREATE INDEX "IX_booking_pet_id" ON booking.booking (pet_id);
CREATE INDEX "IX_booking_status" ON booking.booking (status);
CREATE INDEX "IX_booking_details_booking_id" ON booking.booking_details (booking_id);

-- ============================================================
-- 5. Schema operation
-- ============================================================

CREATE TABLE operation.room (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    room_name character varying(100) NOT NULL,
    room_type character varying(50) NOT NULL,
    status character varying(30) NOT NULL DEFAULT 'AVAILABLE',
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    updated_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_room" PRIMARY KEY (id),
    CONSTRAINT ck_room_status CHECK (status IN ('AVAILABLE', 'UNAVAILABLE', 'MAINTENANCE'))
);

CREATE TABLE operation.staff (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    fullname character varying(150) NOT NULL,
    gender character varying(20) NOT NULL,
    date_of_birth date,
    email character varying(255) NOT NULL,
    phone character varying(30) NOT NULL,
    position character varying(100) NOT NULL,
    role character varying(30) NOT NULL,
    hired_date date,
    avatar_url text,
    note text,
    status character varying(30) NOT NULL DEFAULT 'ACTIVE',
    access_stamp uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    updated_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_staff" PRIMARY KEY (id),
    CONSTRAINT ck_staff_gender CHECK (gender IN ('MALE', 'FEMALE', 'OTHER')),
    CONSTRAINT ck_staff_role CHECK (role IN ('MANAGER', 'RECEPTIONIST', 'STAFF', 'ADMIN')),
    CONSTRAINT ck_staff_status CHECK (status IN ('ACTIVE', 'INACTIVE'))
);

CREATE TABLE operation.service_session (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    booking_details_id bigint NOT NULL,
    room_id bigint NOT NULL,
    status character varying(30) NOT NULL DEFAULT 'WAITING',
    expected_start_at timestamp with time zone,
    expected_finish_at timestamp with time zone,
    started_at timestamp with time zone,
    finished_at timestamp with time zone,
    incident_reason character varying(500),
    interrupted_at timestamp with time zone,
    interrupted_by_account_id bigint,
    queue_closed_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    updated_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_service_session" PRIMARY KEY (id),
    CONSTRAINT ck_service_session_actual_time_order CHECK (started_at IS NULL OR finished_at IS NULL OR finished_at >= started_at),
    CONSTRAINT ck_service_session_expected_time_order CHECK (expected_start_at IS NULL OR expected_finish_at IS NULL OR expected_finish_at >= expected_start_at),
    CONSTRAINT ck_service_session_incident CHECK ((status = 'INTERRUPTED') = (incident_reason IS NOT NULL AND interrupted_at IS NOT NULL)),
    CONSTRAINT ck_service_session_status CHECK (status IN ('WAITING', 'IN_PROGRESS', 'COMPLETED', 'CANCELLED', 'INTERRUPTED')),
    CONSTRAINT fk_service_session_room FOREIGN KEY (room_id) REFERENCES operation.room (id) ON DELETE RESTRICT
);

CREATE TABLE operation.staff_shift (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    staff_id bigint NOT NULL,
    shift_date date NOT NULL,
    start_time time NOT NULL,
    end_time time NOT NULL,
    status character varying(30) NOT NULL DEFAULT 'SCHEDULED',
    started_at timestamp with time zone,
    finished_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    updated_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_staff_shift" PRIMARY KEY (id),
    CONSTRAINT ck_staff_shift_actual_time_order CHECK (started_at IS NULL OR finished_at IS NULL OR finished_at >= started_at),
    CONSTRAINT ck_staff_shift_status CHECK (status IN ('SCHEDULED', 'WORKING', 'COMPLETED', 'CANCELLED')),
    CONSTRAINT ck_staff_shift_time_order CHECK (end_time > start_time),
    CONSTRAINT fk_staff_shift_staff FOREIGN KEY (staff_id) REFERENCES operation.staff (id) ON DELETE RESTRICT
);

CREATE TABLE operation.staff_assignment (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    service_session_id bigint NOT NULL,
    staff_id bigint NOT NULL,
    assigned_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    revoked_at timestamp with time zone,
    assigned_by_account_id bigint,
    revoked_by_account_id bigint,
    replaced_by_assignment_id bigint,
    CONSTRAINT "PK_staff_assignment" PRIMARY KEY (id),
    CONSTRAINT fk_staff_assignment_service_session FOREIGN KEY (service_session_id) REFERENCES operation.service_session (id) ON DELETE RESTRICT,
    CONSTRAINT fk_staff_assignment_staff FOREIGN KEY (staff_id) REFERENCES operation.staff (id) ON DELETE RESTRICT
);

CREATE TABLE operation.staff_notification (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    staff_assignment_id bigint NOT NULL,
    type character varying(30) NOT NULL,
    title character varying(200) NOT NULL,
    message character varying(1000) NOT NULL,
    read_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL DEFAULT (NOW()),
    CONSTRAINT "PK_staff_notification" PRIMARY KEY (id),
    CONSTRAINT ck_staff_notification_type CHECK (type IN ('ASSIGNED', 'REASSIGNED', 'REMINDER')),
    CONSTRAINT fk_staff_notification_staff_assignment FOREIGN KEY (staff_assignment_id) REFERENCES operation.staff_assignment (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX "IX_room_room_name" ON operation.room (room_name);
CREATE UNIQUE INDEX "IX_service_session_booking_details_id" ON operation.service_session (booking_details_id);
CREATE INDEX ix_service_session_open_queue ON operation.service_session (booking_details_id) WHERE queue_closed_at IS NULL;
CREATE INDEX "IX_service_session_room_id" ON operation.service_session (room_id);
CREATE INDEX "IX_service_session_status" ON operation.service_session (status);
CREATE UNIQUE INDEX "IX_staff_email" ON operation.staff (email);
CREATE UNIQUE INDEX "IX_staff_phone" ON operation.staff (phone);
CREATE INDEX "IX_staff_assignment_service_session_id" ON operation.staff_assignment (service_session_id);
CREATE UNIQUE INDEX "IX_staff_assignment_service_session_id_staff_id" ON operation.staff_assignment (service_session_id, staff_id) WHERE revoked_at IS NULL;
CREATE INDEX "IX_staff_assignment_staff_id" ON operation.staff_assignment (staff_id);
CREATE INDEX "IX_staff_notification_staff_assignment_id_read_at" ON operation.staff_notification (staff_assignment_id, read_at);
CREATE INDEX "IX_staff_shift_shift_date" ON operation.staff_shift (shift_date);
CREATE INDEX "IX_staff_shift_staff_id_shift_date" ON operation.staff_shift (staff_id, shift_date);

-- ============================================================
-- 6. Schema billing
-- ============================================================

CREATE TABLE billing.invoice (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    booking_id bigint NOT NULL,
    subtotal numeric(18,2) NOT NULL,
    discount_amount numeric(18,2) NOT NULL,
    total_amount numeric(18,2) NOT NULL,
    status character varying NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    paid_at timestamp with time zone,
    CONSTRAINT "PK_invoice" PRIMARY KEY (id),
    CONSTRAINT ck_invoice_status CHECK (status IN ('DRAFT', 'UNPAID', 'PARTIALLY_PAID', 'PAID', 'CANCELLED')),
    CONSTRAINT ck_invoice_totals CHECK (discount_amount >= 0 AND discount_amount <= subtotal AND total_amount = subtotal - discount_amount)
);

CREATE TABLE billing.invoice_item (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    invoice_id bigint NOT NULL,
    booking_details_id bigint NOT NULL,
    description text NOT NULL,
    unit_price numeric(18,2) NOT NULL,
    CONSTRAINT "PK_invoice_item" PRIMARY KEY (id),
    CONSTRAINT ck_invoice_item_unit_price CHECK (unit_price >= 0),
    CONSTRAINT "FK_invoice_item_invoice_invoice_id" FOREIGN KEY (invoice_id) REFERENCES billing.invoice (id) ON DELETE RESTRICT
);

CREATE TABLE billing.payment (
    id bigint GENERATED BY DEFAULT AS IDENTITY,
    invoice_id bigint NOT NULL,
    amount numeric(18,2) NOT NULL,
    payment_method character varying NOT NULL,
    status character varying NOT NULL,
    transaction_reference character varying,
    paid_at timestamp with time zone,
    collected_by_account_id bigint,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone NOT NULL,
    CONSTRAINT "PK_payment" PRIMARY KEY (id),
    CONSTRAINT ck_payment_amount CHECK (amount > 0),
    CONSTRAINT ck_payment_method CHECK (payment_method IN ('CASH', 'BANK_TRANSFER', 'CARD', 'E_WALLET')),
    CONSTRAINT ck_payment_status CHECK (status IN ('PENDING', 'SUCCESS', 'FAILED', 'REFUNDED')),
    CONSTRAINT "FK_payment_invoice_invoice_id" FOREIGN KEY (invoice_id) REFERENCES billing.invoice (id) ON DELETE RESTRICT
);

CREATE INDEX "IX_invoice_booking_id" ON billing.invoice (booking_id);
CREATE INDEX "IX_invoice_created_at" ON billing.invoice (created_at);
CREATE INDEX "IX_invoice_status" ON billing.invoice (status);
CREATE UNIQUE INDEX ux_invoice_active_booking ON billing.invoice (booking_id) WHERE status <> 'CANCELLED';
CREATE INDEX "IX_invoice_item_booking_details_id" ON billing.invoice_item (booking_details_id);
CREATE INDEX "IX_invoice_item_invoice_id" ON billing.invoice_item (invoice_id);
CREATE INDEX "IX_payment_invoice_id" ON billing.payment (invoice_id);
CREATE UNIQUE INDEX ux_payment_transaction_reference ON billing.payment (transaction_reference) WHERE transaction_reference IS NOT NULL;

-- ============================================================
-- 7. Lịch sử migration của EF Core (để `dotnet ef database update` không tạo lại bảng)
-- ============================================================

CREATE TABLE petspa_auth."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
INSERT INTO petspa_auth."__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
    ('20261121021731_InitialAuth', '10.0.13'),
    ('20261121101522_AddAccountTimestamps', '10.0.13'),
    ('20261208192547_AddAccountLockout', '10.0.13');

CREATE TABLE customer."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
INSERT INTO customer."__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
    ('20261121021812_InitialCustomer', '10.0.13'),
    ('20261211144011_AddCustomerPetStatusChecks', '10.0.13');

CREATE TABLE resource."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
INSERT INTO resource."__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
    ('20261121021836_InitialResource', '10.0.13'),
    ('20261213123046_DropRedundantIndexes', '10.0.13');

CREATE TABLE booking."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
INSERT INTO booking."__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
    ('20261121021758_InitialBooking', '10.0.13'),
    ('20261211133829_AddBookingCancelledBy', '10.0.13'),
    ('20261213125127_RemoveRedundantColumns', '10.0.13'),
    ('20261213130803_ServiceIncident', '10.0.13');

CREATE TABLE operation."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
INSERT INTO operation."__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
    ('20261121021825_InitialOperation', '10.0.13'),
    ('20261121023706_NormalizeStaffNotificationAssignment', '10.0.13'),
    ('20261121043554_LinkServiceSessionsToBookings', '10.0.13'),
    ('20261211133944_AddAssignmentActors', '10.0.13'),
    ('20261213125117_RemoveRedundantColumns', '10.0.13'),
    ('20261213130744_ServiceIncident', '10.0.13'),
    ('20261214154140_CloseSessionQueue', '10.0.13'),
    ('20261214162210_RemoveIdempotencyKey', '10.0.13');

CREATE TABLE billing."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);
INSERT INTO billing."__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES
    ('20261121021744_InitialBilling', '10.0.13'),
    ('20261128113227_CompleteBilling', '10.0.13'),
    ('20261211134541_AddPaymentCollectedBy', '10.0.13'),
    ('20261213125137_RemoveRedundantColumns', '10.0.13'),
    ('20261214162127_RemoveIdempotencyKey', '10.0.13');

COMMIT;
```
