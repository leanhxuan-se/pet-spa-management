# PET SPA MANAGEMENT — THIẾT KẾ USE CASE THEO MODULE

| | |
|---|---|
| **Phiên bản** | 4.0 (thay bản 3.0 ngày 19/11/2026) |
| **Ngày cập nhật** | 30/12/2026 |
| **Phạm vi** | AUTH + 5 module nghiệp vụ, 51 luồng (30 use case gốc, 11 quy trình con, 9 luồng bổ sung, E2E-01) |
| **Nguồn đối chiếu** | `openapi.yaml`, endpoint và service hiện tại, `docs/decisions.md` (D-01 → D-28) |
| **Tài liệu đi kèm** | `02_ERD_v4.md`, `03_Quy_tac_nghiep_vu_v4.md`, `PetSpa_Sequence_Diagrams_Editable.md` (sơ đồ trình tự) |

> So với bản 3.0: mọi route đã được triển khai nên cột API ghi **Đã có** thay cho "Đề xuất/Kết hợp"; route đổi theo D-02 (đăng nhập chung), D-09 (`/api/rooms`, `/api/bookings/{id}`) và D-10 (PATCH một phần, route lồng của Resource). Thêm 4 luồng mới: AUTH-02, AUTH-03, AUTH-04, CUS-07; D-20 thêm AUTH-05, CUS-08 (đặt lại mật khẩu bằng mã); D-22 thêm AUTH-06 (tự đổi mật khẩu, hồ sơ của mình); D-27 thêm RES-03 (gợi ý dịch vụ bằng AI).

## 1. Phạm vi và ranh giới

### 1.1 Actor

| Actor | Trách nhiệm | Giới hạn |
|---|---|---|
| Khách hàng | Kích hoạt tài khoản, đăng nhập, xem/sửa hồ sơ mình, xem thú cưng và booking của mình, xem danh mục dịch vụ, nhận gợi ý dịch vụ theo nhu cầu. | Không sửa trạng thái hồ sơ, không tạo/sửa thú cưng, không đặt lịch qua API. Tự đổi mật khẩu (AUTH-06). |
| Lễ tân | Khách hàng, thú cưng (kể cả `specialNote`), booking, bàn giao và điều phối phiên, phân công, gửi nhắc việc, hóa đơn, giảm giá, thu tiền. | Không ghi danh mục, phòng, không quản lý nhân viên. |
| Quản lý | Mọi việc của quầy (kể cả ghi `specialNote`, D-22), cộng quản lý danh mục, phòng, nhân viên STAFF/RECEPTIONIST, ca làm. | Không cấp role MANAGER/ADMIN; không ghi giờ vào/ra ca thay người khác. |
| Nhân viên (STAFF) | Vào/kết thúc ca của mình, nhận thông báo, xem và thực hiện phiên được giao (kèm thông tin chăm sóc `care` chỉ đọc), xem/sửa hồ sơ của mình, tự đổi mật khẩu. | Chỉ thao tác theo phân công còn hiệu lực; không gửi nhắc việc; không thấy tên/SĐT khách. Chỉ role STAFF được xếp ca và nhận phân công. |
| Admin | Quản trị nhân viên, tài khoản nhân viên, ca làm (chỉ xếp cho STAFF), tự đổi mật khẩu. | Mọi nghiệp vụ quầy trả 403 (D-06), kể cả `specialNote`. |
| Hệ thống | Tự tạo thông báo giao việc/đổi người, đồng bộ trạng thái dòng booking, khóa tạm đăng nhập. | — |

"Quầy" = lễ tân + quản lý.

### 1.2 Module

| Module | Trách nhiệm | Bảng |
|---|---|---|
| AUTH | Tài khoản đăng nhập, JWT, kích hoạt, đăng xuất, khóa tạm | petspa_auth.accounts |
| CUSTOMER | Hồ sơ khách và thú cưng, `specialNote` | customer, pet |
| RESOURCE | Danh mục, dịch vụ, tùy chọn đặt được | category, service, service_options |
| BOOKING | Lịch, dòng dịch vụ, liên hệ, mốc bàn giao, chốt | booking, booking_details |
| OPERATION | Phòng, nhân viên, ca, phiên, phân công, thông báo | room, staff, staff_shift, service_session, staff_assignment, staff_notification |
| BILLING | Hóa đơn, giảm giá, thu tiền | invoice, invoice_item, payment |

## 2. Sơ đồ Use Case

### 2.1 Tổng quan

```mermaid
flowchart LR
    KH(["👤 Khách hàng"])
    LT(["👤 Lễ tân"])
    QL(["👤 Quản lý"])
    NV(["👤 Nhân viên"])
    AD(["👤 Admin"])

    subgraph SYS["Hệ thống PetSpa"]
        AUTH["AUTH<br/>Đăng nhập · Kích hoạt · Đăng xuất · Đổi mật khẩu · Tài khoản NV"]
        CUS["CUSTOMER<br/>Khách hàng · Thú cưng"]
        RES["RESOURCE<br/>Danh mục · Dịch vụ · Tùy chọn"]
        BOOK["BOOKING<br/>Lịch đặt · Tiếp nhận · Chốt"]
        OPS["OPERATION<br/>Phòng · Nhân viên · Ca · Phiên · Phân công"]
        BILL["BILLING<br/>Hóa đơn · Giảm giá · Thu tiền"]
    end

    KH --- AUTH
    KH --- CUS
    KH --- RES
    KH --- BOOK
    LT --- AUTH
    LT --- CUS
    LT --- RES
    LT --- BOOK
    LT --- OPS
    LT --- BILL
    QL --- AUTH
    QL --- CUS
    QL --- RES
    QL --- BOOK
    QL --- OPS
    QL --- BILL
    NV --- AUTH
    NV --- OPS
    AD --- AUTH
    AD --- OPS
```

### 2.2 Xác thực, khách hàng, danh mục

```mermaid
flowchart LR
    KH(["👤 Khách hàng"])
    Q(["👤 Quầy<br/>lễ tân + quản lý"])
    QL(["👤 Quản lý"])
    ST(["👤 Nhân sự<br/>(mọi role)"])
    MA(["👤 Quản lý / Admin"])

    subgraph A["AUTH"]
        AUTH01(["AUTH-01 Khách đăng nhập"])
        AUTH02(["AUTH-02 Kích hoạt tài khoản khách"])
        AUTH03(["AUTH-03 Đăng xuất"])
        AUTH04(["AUTH-04 Quản lý tài khoản NV"])
        AUTH06(["AUTH-06 Đổi mật khẩu, hồ sơ của mình"])
        CUS06(["CUS-06 Đăng nhập tại quầy"])
    end
    subgraph C["CUSTOMER"]
        CUS01(["CUS-01 Xem/sửa hồ sơ khách"])
        CUS02(["CUS-02 Xem/cập nhật thú cưng"])
        CUS03(["CUS-03 Thêm khách"])
        CUS04(["CUS-04 Thêm thú cưng"])
        CUS05(["CUS-05 Vô hiệu hóa khách/thú cưng"])
        CUS07(["CUS-07 Cấp mã kích hoạt"])
        OPS19(["OPS-19 Ghi chú chăm sóc"])
    end
    subgraph R["RESOURCE"]
        RES01(["RES-01 Xem/quản lý danh mục"])
        RES02(["RES-02 Tìm dịch vụ, chọn tùy chọn"])
        RES03(["RES-03 Gợi ý dịch vụ bằng AI"])
    end

    KH --> AUTH01 & AUTH02 & AUTH03 & CUS01 & CUS02 & RES01 & RES02 & RES03
    Q --> CUS06 & AUTH03 & CUS01 & CUS02 & CUS03 & CUS04 & CUS05 & CUS07 & RES02
    Q --> OPS19
    QL --> RES01
    ST --> AUTH03 & AUTH06
    KH --> AUTH06
    MA --> AUTH04
    CUS03 -. "«include»" .-> CUS07
    CUS07 -. "«precede»" .-> AUTH02
    CUS02 -. "«extend» specialNote" .-> OPS19
```

### 2.3 Lịch đặt và hóa đơn

```mermaid
flowchart LR
    Q(["👤 Quầy"])
    KH(["👤 Khách hàng"])

    subgraph B["BOOKING"]
        BOOK01(["BOOK-01 Tạo lịch"])
        BOOK02(["BOOK-02 Đổi dịch vụ"])
        BOOK03(["BOOK-03 Sửa thông tin lịch"])
        BOOK04(["BOOK-04 Hủy lịch"])
        BOOK05(["BOOK-05 Tìm lịch, mở chi tiết"])
        BOOK06(["BOOK-06 Tiếp nhận / chốt"])
        BOOK07(["BOOK-07 Danh sách tổng hợp"])
    end
    subgraph BI["BILLING"]
        BILL01(["BILL-01 Tạo hóa đơn"])
        BILL02(["BILL-02 Giảm giá"])
        BILL03(["BILL-03 Thu tiền"])
        BILL04(["BILL-04 Tìm, xem hóa đơn"])
    end

    Q --> BOOK01 & BOOK02 & BOOK03 & BOOK04 & BOOK05 & BOOK06 & BOOK07
    Q --> BILL01 & BILL02 & BILL03 & BILL04
    KH --> BOOK05
    BOOK01 -. "«include» RES-02" .-> BOOK02
    BOOK06 -. "«precede»" .-> BILL01
```

### 2.4 Vận hành

```mermaid
flowchart LR
    Q(["👤 Quầy"])
    QL(["👤 Quản lý"])
    MA(["👤 Quản lý / Admin"])
    NV(["👤 Nhân viên"])

    subgraph O1["Phòng và nhân sự"]
        OPS01(["OPS-01 Quản lý phòng"])
        OPS02(["OPS-02 Quản lý nhân viên"])
    end
    subgraph O2["Ca làm"]
        OPS03(["OPS-03 Xem ca"])
        OPS04(["OPS-04 Tìm ca"])
        OPS05(["OPS-05 Tạo ca"])
        OPS06(["OPS-06 Sửa ca"])
        OPS07(["OPS-07 Hủy ca"])
        OPS08(["OPS-08 Vào/kết thúc ca"])
    end
    subgraph O3["Khả dụng và phiên"]
        OPS09(["OPS-09 Tra phòng"])
        OPS10(["OPS-10 Tra nhân viên"])
        OPS11(["OPS-11 Bàn giao nhóm phiên"])
        OPS12(["OPS-12 Điều chỉnh phiên"])
        OPS13(["OPS-13 Báo sự cố phiên"])
        OPS22(["OPS-22 Theo dõi nhóm phiên"])
    end
    subgraph O4["Phân công và thực hiện"]
        OPS14(["OPS-14 Phân công + thông báo"])
        OPS15(["OPS-15 Đổi người"])
        OPS16(["OPS-16 Thu hồi phân công"])
        OPS17(["OPS-17 Nhắc việc, đọc thông báo"])
        OPS18(["OPS-18 Bắt đầu phiên"])
        OPS20(["OPS-20 Hoàn tất phiên"])
        OPS21(["OPS-21 NV đăng nhập, nhận việc"])
    end

    QL --> OPS01
    MA --> OPS02 & OPS03 & OPS04 & OPS05 & OPS06 & OPS07
    Q --> OPS09 & OPS10 & OPS11 & OPS12 & OPS13 & OPS14 & OPS15 & OPS16 & OPS17 & OPS22
    NV --> OPS08 & OPS13 & OPS17 & OPS18 & OPS20 & OPS21
    OPS03 -. "«extend»" .-> OPS04
    OPS11 -. "«include»" .-> OPS09
    OPS14 -. "«include»" .-> OPS10
    OPS18 -. "«precede»" .-> OPS20
```

## 3. Danh mục Use Case

Cột "Đổi" ghi điểm khác bản 3.0.

### Xác thực và khách hàng

| Mã | Use Case | Phạm vi | API | Đổi |
|---|---|---|---|---|
| AUTH-01 | Khách đăng nhập và mở trang cá nhân | Bổ sung | Đã có | Route chung (D-02) |
| AUTH-02 | Khách kích hoạt tài khoản bằng mã | **Mới** | Đã có | D-03 |
| AUTH-03 | Đăng xuất, thu hồi token | **Mới** | Đã có | D-04 |
| AUTH-04 | Cấp và quản lý tài khoản nhân viên | **Mới** | Đã có | D-01, D-06 |
| AUTH-05 | Khách đặt lại mật khẩu bằng mã | **Mới** | Đã có | D-20 |
| AUTH-06 | Tự đổi mật khẩu và xem/sửa hồ sơ của mình | **Mới** | Đã có | D-22 |
| CUS-01 | Xem và sửa hồ sơ khách hàng | Bắt buộc | Đã có | PATCH |
| CUS-02 | Xem và cập nhật hồ sơ thú cưng | Bắt buộc | Đã có | PATCH |
| CUS-03 | Thêm khách hàng | Bắt buộc | Đã có | Không nhập mật khẩu |
| CUS-04 | Thêm thú cưng cho khách | Bắt buộc | Đã có | `customerId` trên URL |
| CUS-05 | Vô hiệu hóa khách hàng hoặc thú cưng | Mở rộng | Đã có | PATCH `status` |
| CUS-06 | Đăng nhập tại quầy | Bắt buộc | Đã có | Route chung |
| CUS-07 | Cấp mã kích hoạt cho khách | **Mới** | Đã có | D-03 |
| CUS-08 | Cấp mã đặt lại mật khẩu cho khách | **Mới** | Đã có | D-20 |

### Danh mục và dịch vụ

| Mã | Use Case | Phạm vi | API | Đổi |
|---|---|---|---|---|
| RES-01 | Xem và quản lý danh mục dịch vụ | Bắt buộc | Đã có | Route lồng, đọc ẩn danh |
| RES-02 | Tìm dịch vụ và chọn tùy chọn phù hợp | Bắt buộc | Đã có | |
| RES-03 | Gợi ý dịch vụ theo nhu cầu bằng AI | **Mới** | Đã có | D-27 |

### Lịch đặt

| Mã | Use Case | Phạm vi | API | Đổi |
|---|---|---|---|---|
| BOOK-01 | Tạo lịch đặt | Bắt buộc | Đã có | Kiểm tra loài/cân nặng, không quá khứ |
| BOOK-02 | Thay đổi dịch vụ trong lịch | Bắt buộc | Đã có | Gộp vào PATCH |
| BOOK-03 | Cập nhật thông tin lịch | Bắt buộc | Đã có | Gộp vào PATCH |
| BOOK-04 | Hủy lịch tại quầy | Bắt buộc | Đã có | |
| BOOK-05 | Tìm lịch và mở chi tiết | Bắt buộc | Đã có | Khách đọc lịch của mình |
| BOOK-06 | Cập nhật trạng thái booking | Bắt buộc | Đã có | `/api/bookings/{id}` |
| BOOK-07 | Xem tổng hợp các lịch | Quy trình con | Đã có | |

### Vận hành

| Mã | Use Case | Phạm vi | API | Đổi |
|---|---|---|---|---|
| OPS-01 | Quản lý phòng | Mở rộng | Đã có | `/api/rooms` |
| OPS-02 | Xem, thêm, sửa, ngừng sử dụng nhân viên | Mở rộng | Đã có | PATCH |
| OPS-03 | Xem toàn bộ ca làm | Mở rộng | Đã có | |
| OPS-04 | Tìm ca làm theo tiêu chí | Quy trình con | Đã có | |
| OPS-05 | Tạo ca làm | Quy trình con | Đã có | |
| OPS-06 | Điều chỉnh ca làm | Quy trình con | Đã có | PATCH |
| OPS-07 | Hủy ca làm | Quy trình con | Đã có | |
| OPS-08 | Ghi nhận vào ca và kết thúc ca | Quy trình con | Đã có | PATCH `status` |
| OPS-09 | Tra cứu phòng hiện tại hoặc theo khoảng giờ | Bắt buộc | Đã có | |
| OPS-10 | Tra nhân viên rảnh hoặc bận | Bắt buộc | Đã có | |
| OPS-11 | Tạo nhóm phiên dịch vụ | Bắt buộc | Đã có | |
| OPS-12 | Điều chỉnh phiên dịch vụ | Quy trình con | Đã có | PATCH |
| OPS-13 | Báo sự cố phiên dịch vụ **[Đổi, D-24]** | Quy trình con | Đã có | Thay cho hủy phiên |
| OPS-14 | Phân công và tự gửi thông báo lần đầu | Bắt buộc | Đã có | |
| OPS-15 | Điều chỉnh phân công | Quy trình con | Đã có | PATCH |
| OPS-16 | Hủy phân công | Quy trình con | Đã có | |
| OPS-17 | Nhắc việc và nhận thông báo | Quy trình con | Đã có | PATCH `isRead` |
| OPS-18 | Bắt đầu dịch vụ được giao | Bắt buộc | Đã có | PATCH `status` |
| OPS-19 | Quầy cập nhật ghi chú chăm sóc | Mở rộng | Đã có | Gộp vào PATCH pet |
| OPS-20 | Hoàn tất phiên dịch vụ | Bắt buộc | Đã có | PATCH `status` |
| OPS-21 | Nhân viên đăng nhập và nhận danh sách việc | Bắt buộc | Đã có | Thêm ca của tôi |
| OPS-22 | Theo dõi phiên, gom theo booking | Bắt buộc | Đã có | Hỏi lại mỗi 15 giây |

### Hóa đơn, tổng hợp

| Mã | Use Case | Phạm vi | API | Đổi |
|---|---|---|---|---|
| BILL-01 | Tạo hóa đơn | Bắt buộc | Đã có | |
| BILL-02 | Áp dụng giảm giá | Mở rộng | Đã có | PATCH invoice |
| BILL-03 | Ghi nhận thanh toán | Bắt buộc | Đã có | |
| BILL-04 | Tìm và xem hóa đơn | Bắt buộc | Đã có | |
| E2E-01 | Từ tiếp nhận đến chốt nhóm phiên và thu tiền | Tổng hợp | Đã có | |

## 4. Đặc tả Use Case

Mỗi mục ghi: người tham gia · luồng chính · API · quy tắc liên quan (mã trong `03_Quy_tac_nghiep_vu_v4.md`). Sơ đồ trình tự chi tiết xem `PetSpa_Sequence_Diagrams_Editable.md`.

### AUTH-01 Khách đăng nhập và mở trang cá nhân
- **Người tham gia:** Khách hàng.
- **Luồng:** Nhập số điện thoại và mật khẩu → Auth kiểm tra tài khoản bật, không bị khóa, hồ sơ ACTIVE, mật khẩu đúng → phát JWT (15 phút) role `customer`. WPF tải song song hồ sơ và thú cưng theo `user.id`. Sai → 401 chung; 400 đánh dấu trường; 429 khi quá tần suất.
- **API:** `POST /api/auth/login` · `GET /api/customers/{id}` · `GET /api/customers/{id}/pets`
- **Quy tắc:** BR-AUTH-01, 02, 04, 05.

### AUTH-02 Khách kích hoạt tài khoản bằng mã **[Mới]**
- **Người tham gia:** Khách hàng.
- **Luồng:** Khách nhận mã kích hoạt từ quầy (CUS-07), nhập số điện thoại, mã và mật khẩu mới → Auth xác minh mã còn hạn (15 phút), khớp số và hồ sơ khách ACTIVE → tạo tài khoản (201). Mã sai/hết hạn hoặc dữ liệu sai → 400; hồ sơ hoặc số đã có tài khoản → 409; quá 10 lần/phút/IP → 429.
- **API:** `POST /api/auth/register`
- **Quy tắc:** BR-AUTH-07.

### AUTH-03 Đăng xuất **[Mới]**
- **Người tham gia:** Mọi tài khoản.
- **Luồng:** WPF gọi đăng xuất → Auth tăng `token_version` → mọi token cũ của tài khoản bị từ chối (401) ngay lập tức, trên mọi thiết bị.
- **API:** `POST /api/auth/logout` (204)
- **Quy tắc:** BR-AUTH-06.

### AUTH-04 Cấp và quản lý tài khoản nhân viên **[Mới]**
- **Người tham gia:** Quản lý (với STAFF, RECEPTIONIST), Admin (mọi role).
- **Luồng:** Sau khi có hồ sơ nhân viên (OPS-02), cấp tài khoản đăng nhập bằng số điện thoại của hồ sơ và mật khẩu ban đầu. Sau đó có thể đổi mật khẩu, tắt hoặc bật tài khoản; tắt/đổi mật khẩu thu hồi token cũ. Không được làm mất admin cuối cùng (409).
- **API:** `POST /api/auth/staff-accounts` · `PATCH /api/auth/staff-accounts/{staffId}`
- **Quy tắc:** BR-AUTH-06, 08.

### AUTH-05 Khách đặt lại mật khẩu bằng mã **[Mới]**
- **Người tham gia:** Khách hàng.
- **Luồng:** Khách nhận mã từ quầy (CUS-08), nhập số điện thoại, mã và mật khẩu mới → Auth kiểm tra mã còn hạn (15 phút) và chưa dùng → đổi mật khẩu, gỡ khóa tạm, thu hồi mọi phiên cũ (204). Thông tin sai → 400; quá 10 lần/phút/IP → 429.
- **API:** `POST /api/auth/password-reset`
- **Quy tắc:** BR-AUTH-06, 10.

### AUTH-06 Tự đổi mật khẩu và xem/sửa hồ sơ của mình **[Mới]**
- **Người tham gia:** Mọi tài khoản đăng nhập (đổi mật khẩu); nhân viên mọi role (hồ sơ của mình).
- **Luồng:** Nhập mật khẩu hiện tại và mật khẩu mới → Auth xác minh mật khẩu hiện tại, đổi mật khẩu, thu hồi mọi token kể cả token đang dùng (204) → WPF yêu cầu đăng nhập lại. Mật khẩu hiện tại sai hoặc mật khẩu mới trùng mật khẩu cũ → 400; sai mật khẩu hiện tại được tính vào bộ đếm khóa tạm; quá 10 lần/phút/IP → 429. Nhân viên mở và sửa `fullName`, `gender`, `dateOfBirth`, `email`, `phone`, `avatarUrl` của mình; `role`, `status`, `position`, `hiredDate`, `note` do quản lý/admin đặt (gửi vào → 400); đổi `phone` đồng bộ số đăng nhập, trùng số → 409.
- **API:** `POST /api/auth/change-password` · `GET /api/me/profile` · `PATCH /api/me/profile`
- **Quy tắc:** BR-AUTH-11, 12.

### CUS-01 Xem và sửa hồ sơ khách hàng
- **Người tham gia:** Khách (hồ sơ mình, trừ `status`), quầy.
- **Luồng:** Quầy tìm theo tên hoặc số điện thoại, hoặc chọn từ danh sách phân trang; hoặc khách mở hồ sơ của mình → sửa trường cần đổi → PATCH. 403 khi sửa hồ sơ người khác hoặc khách gửi `status`; 409 khi trùng số/email.
- **API:** `GET /api/customers?keyword=&cursor=&pageSize=` · `GET /api/customers/{id}` · `PATCH /api/customers/{id}`
- **Quy tắc:** BR-CUS-02, 06, BR-GEN-09.

### CUS-02 Xem và cập nhật hồ sơ thú cưng
- **Người tham gia:** Khách (chỉ xem thú cưng mình), quầy (sửa).
- **Luồng:** Mở danh sách thú cưng của khách → chi tiết → quầy PATCH các trường cần đổi. `specialNote` do quầy (lễ tân, quản lý) ghi; admin bị chặn từ route (D-06).
- **API:** `GET /api/customers/{customerId}/pets` · `GET /api/pets/{id}` · `PATCH /api/pets/{id}`
- **Quy tắc:** BR-CUS-05, 06, 08.

### CUS-03 Thêm khách hàng
- **Người tham gia:** Quầy.
- **Luồng:** Nhập họ tên, số điện thoại (và email, ngày sinh… nếu có) → hồ sơ ACTIVE, 201 kèm `Location`. Trùng số → 409, WPF hướng sang hồ sơ hiện có. Muốn khách tự đăng nhập thì tiếp CUS-07.
- **API:** `POST /api/customers`
- **Quy tắc:** BR-CUS-01, 02, 03.

### CUS-04 Thêm thú cưng cho khách
- **Người tham gia:** Quầy.
- **Luồng:** Chọn khách ACTIVE → nhập tên, loài, cân nặng… → Customer kiểm tra hồ sơ chủ còn ACTIVE rồi lưu. `specialNote` do lễ tân hoặc quản lý ghi (D-22).
- **API:** `POST /api/customers/{customerId}/pets`
- **Quy tắc:** BR-CUS-04, 05, 08.

### CUS-05 Vô hiệu hóa khách hàng hoặc thú cưng
- **Người tham gia:** Quầy.
- **Luồng:** Xác nhận đúng đối tượng → PATCH `status: "INACTIVE"`. Lịch sử giữ nguyên; booking mới với hồ sơ này bị từ chối. Khách INACTIVE mất phiên đăng nhập.
- **API:** `PATCH /api/customers/{id}` · `PATCH /api/pets/{id}`
- **Quy tắc:** BR-CUS-03, 07, BR-AUTH-06.

### CUS-06 Đăng nhập tại quầy
- **Người tham gia:** Lễ tân, quản lý.
- **Luồng:** Như AUTH-01 nhưng tài khoản gắn hồ sơ nhân viên; JWT mang role và `staff_id`; WPF mở màn hình theo role.
- **API:** `POST /api/auth/login`
- **Quy tắc:** BR-AUTH-01 → 05.

### CUS-07 Cấp mã kích hoạt cho khách **[Mới]**
- **Người tham gia:** Quầy.
- **Luồng:** Sau khi xác minh khách tại quầy, quầy yêu cầu mã → Auth trả `activationToken` gắn mã khách và số điện thoại, hiệu lực 15 phút → quầy chuyển mã cho khách để thực hiện AUTH-02.
- **API:** `POST /api/auth/customers/{customerId}/activation`
- **Quy tắc:** BR-AUTH-07.

### CUS-08 Cấp mã đặt lại mật khẩu cho khách **[Mới]**
- **Người tham gia:** Quầy.
- **Luồng:** Xác minh khách tại quầy → yêu cầu mã → Auth trả `resetToken` hiệu lực 15 phút, dùng một lần → quầy chuyển mã cho khách để thực hiện AUTH-05. Khách chưa có tài khoản hoặc INACTIVE → 404.
- **API:** `POST /api/auth/customers/{customerId}/password-reset`
- **Quy tắc:** BR-AUTH-10.

### RES-01 Xem và quản lý danh mục dịch vụ
- **Người tham gia:** Quản lý (ghi), mọi người kể cả chưa đăng nhập (đọc).
- **Luồng:** Đọc danh mục → dịch vụ của danh mục → tùy chọn của dịch vụ. Quản lý tạo/PATCH/DELETE (DELETE chuyển INACTIVE). Tải lại sau khi ghi thành công.
- **API:** `GET|POST /api/categories` · `GET|PATCH|DELETE /api/categories/{id}` · `GET|POST /api/categories/{categoryId}/services` · `GET|PATCH|DELETE /api/services/{id}` · `GET|POST /api/services/{serviceId}/options` · `GET|PATCH|DELETE /api/services/{serviceId}/options/{optionId}`
- **Quy tắc:** BR-RES-01 → 04, 07.

### RES-02 Tìm dịch vụ và chọn tùy chọn phù hợp
- **Người tham gia:** Khách, quầy.
- **Luồng:** Lọc dịch vụ theo danh mục và từ khóa → xem tùy chọn (có thể lọc theo loài, cân nặng) với thời lượng, giá → chọn tùy chọn cho booking. Không có kết quả → giữ tiêu chí.
- **API:** `GET /api/services?categoryId=&keyword=` · `GET /api/services/{serviceId}/options`
- **Quy tắc:** BR-RES-03, 05.

### RES-03 Gợi ý dịch vụ theo nhu cầu bằng AI **[Mới, D-27]**
- **Người tham gia:** Khách.
- **Luồng:** Nhập mô tả nhu cầu, chọn loài, cân nặng (có thể bỏ) → server lọc tùy chọn đặt được → Gemini chọn tối đa 5 tùy chọn kèm lý do → WPF hiện tên, giá, thời lượng lấy từ database. Không có tùy chọn phù hợp → danh sách rỗng, mời khách xem danh mục.
- **Ngoại lệ:** Dữ liệu sai → 400; tài khoản nhân sự → 403; quá 5 lần/phút → 429; Gemini lỗi, quá 15 giây hoặc chưa cấu hình khóa → 503, khách vẫn tìm được ở RES-02.
- **API:** `POST /api/services/suggestions` `{ description, species, weight }`
- **Quy tắc:** BR-RES-03, 05, 08.

### BOOK-01 Tạo lịch đặt
- **Người tham gia:** Quầy.
- **Luồng:** Gửi `customerId`, `petId`, `bookingTime` (UTC), `serviceOptionIds`, `note` → Booking kiểm tra chủ–thú cưng ACTIVE, tùy chọn ACTIVE và hợp loài/cân nặng, giờ không ở quá khứ → tạo PENDING, mỗi tùy chọn một dòng ASSIGNED có giá snapshot, chép tên/điện thoại liên hệ.
- **API:** `POST /api/bookings`
- **Quy tắc:** BR-BOOK-01 → 03, BR-RES-05, 06.

### BOOK-02 Thay đổi dịch vụ trong lịch đặt
- **Người tham gia:** Quầy.
- **Luồng:** Gửi toàn bộ `serviceOptionIds` muốn giữ trong PATCH. PENDING được thêm và bỏ dòng; CONFIRMED (đã check-in) chưa bàn giao chỉ được thêm, bỏ dòng → 409 (D-24). Dòng giữ lại giữ giá cũ, dòng mới lấy giá hiện hành. Dịch vụ không thực hiện được sau bàn giao → OPS-13 báo sự cố.
- **API:** `GET /api/bookings/{id}` · `PATCH /api/bookings/{id}` `{ serviceOptionIds }`
- **Quy tắc:** BR-BOOK-07, 08.

### BOOK-03 Cập nhật thông tin lịch đặt
- **Người tham gia:** Quầy.
- **Luồng:** PATCH `bookingTime`, `contactName`, `contactPhone`, `note` (gửi `null` để xóa note) cho lịch PENDING. Trường ngoài hợp đồng/body rỗng → 400; lịch đã tiếp nhận/đóng → 409.
- **API:** `PATCH /api/bookings/{id}`
- **Quy tắc:** BR-BOOK-08, BR-GEN-09.

### BOOK-04 Hủy lịch đặt tại quầy
- **Người tham gia:** Quầy.
- **Luồng:** Chỉ hủy lịch PENDING (chưa check-in). Hủy mềm, mọi dòng → CANCELLED, ghi `cancelledAt`; lặp lại → 204. Lịch CONFIRMED trở đi → 409: lịch đã check-in không hủy được (D-24), dịch vụ không làm được thì xử lý ở OPS-13 rồi chốt ở BOOK-06.
- **API:** `DELETE /api/bookings/{id}`
- **Quy tắc:** BR-BOOK-06.

### BOOK-05 Tìm lịch đặt và mở chi tiết
- **Người tham gia:** Quầy (tìm và mở), khách (mở lịch của mình).
- **Luồng:** Lọc theo ngày, trạng thái, mã khách hoặc số liên hệ → danh sách phân trang cùng thứ tự BOOK-07 → mở chi tiết.
- **API:** `GET /api/bookings?date=&status=&customerId=&contactPhone=&cursor=&pageSize=` · `GET /api/bookings/{id}`
- **Quy tắc:** BR-BOOK-09, 11.

### BOOK-06 Cập nhật trạng thái booking
- **Người tham gia:** Quầy.
- **Luồng:** Khách đến → PATCH `status: "confirmed"` (ghi `checkIn`). Khi OPS-22 báo nhóm đã kết thúc với ít nhất một dòng COMPLETED → PATCH `status: "completed"` → mở BILL-01. Gửi lại trạng thái hiện tại → 200 không ghi; sai điều kiện → 409.
- **API:** `PATCH /api/bookings/{id}` `{ status }`
- **Quy tắc:** BR-BOOK-04, 05, 10.

### BOOK-07 Xem tổng hợp các lịch đặt
- **Người tham gia:** Quầy.
- **Luồng:** Tải trang đầu, dùng `nextCursor` để xem thêm; thứ tự COMPLETED, CONFIRMED, PENDING, CANCELLED → `bookingTime` tăng → id.
- **API:** `GET /api/bookings` · `GET /api/bookings?cursor={nextCursor}`
- **Quy tắc:** BR-BOOK-09.

### OPS-01 Quản lý phòng
- **Người tham gia:** Quản lý (ghi), quầy (xem).
- **Luồng:** Xem danh sách phân trang → thêm phòng (201 kèm `Location`) hoặc PATCH tên, loại, trạng thái (200 kèm phòng sau cập nhật). Trùng tên → 409; đổi trạng thái khi còn phiên đang chạy hoặc sắp tới → 409.
- **API:** `GET /api/rooms` · `GET /api/rooms/{id}` · `POST /api/rooms` · `PATCH /api/rooms/{id}`
- **Quy tắc:** BR-OPS-15.

### OPS-02 Xem, thêm, sửa và ngừng sử dụng nhân viên
- **Người tham gia:** Quản lý (STAFF, RECEPTIONIST), Admin (mọi role).
- **Luồng:** Danh sách phân trang → chi tiết → tạo/PATCH hồ sơ (gồm role, position). DELETE chuyển INACTIVE (204) và thu hồi token; còn phân công hoặc ca chưa xong → 409 (D-13). Tài khoản đăng nhập cấp riêng ở AUTH-04.
- **API:** `GET /api/staff` · `GET /api/staff/{id}` · `POST /api/staff` · `PATCH /api/staff/{id}` · `DELETE /api/staff/{id}`
- **Quy tắc:** BR-OPS-16, BR-AUTH-08.

### OPS-03 Xem toàn bộ ca làm
- **Người tham gia:** Quản lý, Admin.
- **Luồng:** Danh sách ca mọi trạng thái, phân trang `nextCursor`.
- **API:** `GET /api/staff-shifts`

### OPS-04 Tìm ca làm theo tiêu chí
- **Người tham gia:** Quản lý, Admin.
- **Luồng:** Lọc `date`, `staffId`, `status`; đổi bộ lọc thì về trang đầu; rỗng → 200 `items: []`.
- **API:** `GET /api/staff-shifts?date=&staffId=&status=`

### OPS-05 Tạo ca làm
- **Người tham gia:** Quản lý, Admin.
- **Luồng:** Tạo ca SCHEDULED cho nhân viên ACTIVE; `endTime > startTime`; trùng ca khác cùng ngày → 409.
- **API:** `POST /api/staff-shifts`
- **Quy tắc:** BR-OPS-03.

### OPS-06 Điều chỉnh ca làm
- **Người tham gia:** Quản lý, Admin.
- **Luồng:** PATCH `shiftDate`, `startTime`, `endTime` cho ca SCHEDULED; lịch mới phải không trùng ca khác và vẫn bao phủ phiên đã phân công, nếu không → 409 giữ dữ liệu cũ.
- **API:** `PATCH /api/staff-shifts/{id}`
- **Quy tắc:** BR-OPS-03.

### OPS-07 Hủy ca làm
- **Người tham gia:** Quản lý, Admin.
- **Luồng:** Hủy ca SCHEDULED không còn phân công trong khung giờ; ca WORKING/COMPLETED → 409.
- **API:** `DELETE /api/staff-shifts/{id}`
- **Quy tắc:** BR-OPS-03.

### OPS-08 Ghi nhận vào ca và kết thúc ca
- **Người tham gia:** Nhân viên sở hữu ca (chỉ chính chủ, D-22).
- **Luồng:** PATCH `status: "WORKING"` (từ SCHEDULED, ghi `startedAt`) → PATCH `status: "COMPLETED"` (từ WORKING, ghi `finishedAt`; chặn khi còn phiên IN_PROGRESS). Lặp lại → 200 trả mốc đã ghi. Quản lý/admin hoặc nhân viên khác ghi vào ca của người khác → 403.
- **API:** `PATCH /api/staff-shifts/{id}` · `GET /api/me/staff-shifts`
- **Quy tắc:** BR-OPS-10.

### OPS-09 Tra cứu phòng hiện tại hoặc theo khoảng giờ
- **Người tham gia:** Quầy.
- **Luồng:** Không gửi giờ → theo thời điểm server; gửi đủ `startTime`, `endTime` → theo khoảng. Thiếu một mốc hoặc khoảng sai → 400.
- **API:** `GET /api/rooms/available[?startTime=&endTime=]` · `GET /api/rooms/unavailable[?startTime=&endTime=]`
- **Quy tắc:** BR-OPS-01.

### OPS-10 Tra nhân viên rảnh hoặc bận
- **Người tham gia:** Quầy.
- **Luồng:** Như OPS-09; xét ca và phân công còn hiệu lực; chỉ liệt kê nhân viên role STAFF.
- **API:** `GET /api/staff/available` · `GET /api/staff/unavailable`
- **Quy tắc:** BR-OPS-02.

### OPS-11 Tạo nhóm phiên dịch vụ
- **Người tham gia:** Quầy.
- **Luồng:** Gửi `bookingId` + một item cho mỗi dòng (`bookingDetailId`, `roomId`, `expectedStartAt`, `expectedFinishAt`) → Booking contract khóa booking CONFIRMED, trả tập dòng → kiểm tra đúng đủ, phòng khả dụng → ghi phiên WAITING và mốc bàn giao cùng giao dịch (201). Gửi lại đúng nhóm → trả nhóm cũ; sai/thiếu dòng hoặc trùng phòng → 409.
- **API:** `POST /api/service-sessions`
- **Quy tắc:** BR-OPS-04, BR-TX-02.

### OPS-12 Điều chỉnh phiên dịch vụ
- **Người tham gia:** Quầy.
- **Luồng:** PATCH `roomId` và/hoặc giờ dự kiến của phiên WAITING; kiểm tra lại phòng và mọi nhân viên đang được giao; xung đột → 409 giữ cấu hình cũ.
- **API:** `PATCH /api/service-sessions/{id}`
- **Quy tắc:** BR-OPS-05.

### OPS-13 Báo sự cố phiên dịch vụ **[Đổi, D-24]**
- **Người tham gia:** Quầy (lễ tân, quản lý) hoặc nhân viên đang được giao phiên.
- **Tiền điều kiện:** Phiên WAITING hoặc IN_PROGRESS; có sự cố khiến dịch vụ không thể thực hiện tiếp (thú cưng ốm, hoảng loạn, thiết bị hỏng…).
- **Luồng:** Gửi `reason` (1–500 ký tự). Phiên → INTERRUPTED, ghi lý do, thời điểm dừng, tài khoản báo; dòng booking → INTERRUPTED cùng giao dịch (200, trả phiên kèm `incident`). Phân công giữ lại làm lịch sử; phiên không còn chiếm phòng, nhân viên. Booking vẫn CONFIRMED; khi mọi phiên kết thúc, quầy chốt ở BOOK-06. Hóa đơn chỉ thu phí các dịch vụ đã COMPLETED của lịch; dòng INTERRUPTED không tính tiền. Nếu không còn dòng COMPLETED thì không lập hóa đơn.
- **Ngoại lệ:** Thiếu hoặc quá dài lý do → 400; nhân viên không được giao → 403; phiên đã COMPLETED → 409; báo lại phiên đã INTERRUPTED → 200, giữ lần báo đầu.
- **API:** `POST /api/service-sessions/{id}/incident` `{ reason }`
- **Quy tắc:** BR-OPS-05.

### OPS-14 Phân công và tự gửi thông báo lần đầu
- **Người tham gia:** Quầy; Hệ thống tạo thông báo.
- **Luồng:** Chọn nhân viên (thường từ OPS-10) → kiểm tra ACTIVE, ca bao phủ trọn phiên (cùng ngày theo giờ Việt Nam), không trùng phân công → ghi phân công + thông báo ASSIGNED cùng giao dịch (201). Giao lại đúng người → 200.
- **API:** `POST /api/service-sessions/{id}/assignments` `{ staffId }`
- **Quy tắc:** BR-OPS-06.

### OPS-15 Điều chỉnh phân công
- **Người tham gia:** Quầy.
- **Luồng:** PATCH `staffId` mới khi phiên WAITING → thu hồi bản cũ, liên kết bản mới, gửi thông báo REASSIGNED. Chọn đúng người hiện tại → 200 không ghi.
- **API:** `PATCH /api/service-sessions/{id}/assignments/{assignmentId}`
- **Quy tắc:** BR-OPS-07.

### OPS-16 Hủy phân công
- **Người tham gia:** Quầy.
- **Luồng:** Thu hồi phân công của phiên WAITING, giữ lịch sử (204, lặp lại vẫn 204). Nhân viên mất quyền trên phiên; phiên cần phân công lại trước khi bắt đầu.
- **API:** `DELETE /api/service-sessions/{id}/assignments/{assignmentId}`
- **Quy tắc:** BR-OPS-07.

### OPS-17 Nhắc việc và nhận thông báo
- **Người tham gia:** Quầy (gửi nhắc); nhân viên (nhận).
- **Luồng:** Gửi nhắc cho phân công còn hiệu lực của phiên WAITING; mỗi lần gửi tạo một thông báo mới; nhân viên (kể cả người được giao) gửi → 403. Nhân viên thăm dò thông báo (30 giây), mở thông báo → kiểm tra phân công còn hiệu lực → đánh dấu đã đọc.
- **API:** `POST /api/service-sessions/{id}/notifications` · `GET /api/me/notifications` · `GET /api/service-sessions/{id}` · `PATCH /api/me/notifications/{id}` `{ "isRead": true }`
- **Quy tắc:** BR-OPS-12, 14.

### OPS-18 Bắt đầu dịch vụ được giao
- **Người tham gia:** Nhân viên được phân công.
- **Luồng:** PATCH `status: "IN_PROGRESS"` → phiên WAITING, phòng sẵn sàng → ghi `startedAt` một lần, dòng booking → WORKING. Lặp lại → 200.
- **API:** `PATCH /api/service-sessions/{id}`
- **Quy tắc:** BR-OPS-08.

### OPS-19 Quầy cập nhật ghi chú chăm sóc
- **Người tham gia:** Quầy (lễ tân, quản lý).
- **Luồng:** Xác minh đúng thú cưng → PATCH `specialNote` (gửi `null` để xóa). Admin, nhân viên, khách → 403; thú cưng INACTIVE bị từ chối. Nhân viên đọc ghi chú này qua `care` của phiên được giao (OPS-21).
- **API:** `PATCH /api/pets/{id}` `{ specialNote }`
- **Quy tắc:** BR-CUS-08, BR-OPS-11.

### OPS-20 Hoàn tất phiên dịch vụ
- **Người tham gia:** Nhân viên được phân công.
- **Luồng:** PATCH `status: "COMPLETED"` cho phiên IN_PROGRESS → ghi `finishedAt`, dòng booking → COMPLETED cùng giao dịch; đồng bộ lỗi → hoàn tác. Booking vẫn CONFIRMED.
- **API:** `PATCH /api/service-sessions/{id}`
- **Quy tắc:** BR-OPS-09.

### OPS-21 Nhân viên đăng nhập và nhận danh sách việc
- **Người tham gia:** Nhân viên.
- **Luồng:** Đăng nhập (route chung) → WPF tải phiên được giao, thông báo và ca của mình qua `/api/me/...` (staff_id từ JWT). Mỗi phiên được giao kèm `care` chỉ đọc (tên thú cưng, loài, cân nặng, tên dịch vụ, `specialNote`), không có tên/SĐT khách; hết phân công thì không còn xem được. Lỗi tải cho thử lại mà giữ phiên đăng nhập.
- **API:** `POST /api/auth/login` · `GET /api/me/service-sessions` · `GET /api/service-sessions/{id}` · `GET /api/me/notifications` · `GET /api/me/staff-shifts` · `GET`/`PATCH /api/me/profile` (AUTH-06)
- **Quy tắc:** BR-AUTH-02, BR-OPS-12, BR-OPS-17.

### OPS-22 Theo dõi phiên dịch vụ, gom theo booking
- **Người tham gia:** Quầy.
- **Luồng:** Tải nhóm theo `bookingId` khi mở và mỗi 15 giây; mỗi nhóm có đủ phiên kể cả đã kết thúc, số phiên theo trạng thái và cờ sẵn sàng. Báo một lần khi nhóm sẵn sàng: có dòng COMPLETED → BOOK-06 rồi BILL-01 (hoặc chỉ BILL-01 nếu đã chốt); cả nhóm hủy → BOOK-04.
- **API:** `GET /api/service-sessions/current`
- **Quy tắc:** BR-OPS-13, 14.

### BILL-01 Tạo hóa đơn
- **Người tham gia:** Quầy.
- **Luồng:** Gửi `bookingId` đã COMPLETED → lấy dòng COMPLETED, snapshot tên dịch vụ và giá → hóa đơn UNPAID (201). Đã có hóa đơn hiệu lực → 200; chưa đủ điều kiện → 409.
- **API:** `POST /api/invoices`
- **Quy tắc:** BR-BILL-01 → 04, BR-TX-03.

### BILL-02 Áp dụng giảm giá
- **Người tham gia:** Lễ tân, quản lý (D-21).
- **Luồng:** PATCH `discountAmount` từ 0 đến tạm tính trên hóa đơn UNPAID → server tính `totalAmount`. Đặt lại cùng mức → kết quả cũ.
- **API:** `PATCH /api/invoices/{id}` `{ discountAmount }`
- **Quy tắc:** BR-BILL-04, 05.

### BILL-03 Ghi nhận thanh toán
- **Người tham gia:** Quầy.
- **Luồng:** Xác nhận đã nhận đủ tiền mặt hoặc chuyển khoản → gửi `amount` = tổng phải thu, `paymentMethod`, `transactionReference` (tùy chọn) → ghi Payment SUCCESS và Invoice PAID cùng giao dịch, booking giữ COMPLETED → 201 biên nhận. Gửi lại khi hóa đơn đã PAID → 409 (tải lại hóa đơn để in biên nhận); sai tiền/phương thức → 422; lỗi ghi tạm thời → 503.
- **API:** `GET /api/invoices/{id}` · `POST /api/invoices/{id}/payments`
- **Quy tắc:** BR-BILL-06 → 09, BR-TX-04.

### BILL-04 Tìm và xem hóa đơn
- **Người tham gia:** Quầy.
- **Luồng:** Lọc theo `bookingId`, `status`, khoảng thời gian → mở chi tiết với dòng snapshot, giảm giá, tổng tiền và các lần thu.
- **API:** `GET /api/invoices?bookingId=&status=&from=&to=&cursor=&pageSize=` · `GET /api/invoices/{id}`
- **Quy tắc:** BR-BILL-10.

### E2E-01 Từ tiếp nhận đến chốt nhóm phiên và thu tiền
- **Người tham gia:** Quầy, nhân viên.
- **Luồng:** Xem bảng mục 15 của `03_Quy_tac_nghiep_vu_v4.md`.
- **API:** `POST /api/bookings` · `PATCH /api/bookings/{id}` · `POST /api/service-sessions` · `POST /api/service-sessions/{id}/assignments` · `PATCH /api/service-sessions/{id}` · `GET /api/service-sessions/current` · `POST /api/invoices` · `POST /api/invoices/{id}/payments`

## 5. Phạm vi triển khai

| Nhóm | Bắt buộc | Mở rộng | Quy trình con | Bổ sung/Mới |
|---|---|---|---|---|
| AUTH | — | — | — | 6 (AUTH-01 → 06) |
| CUSTOMER | 5 | 1 | 0 | 2 (CUS-07, 08) |
| RESOURCE | 2 | 0 | 0 | 1 (RES-03) |
| BOOKING | 6 | 0 | 1 | — |
| OPERATION | 8 | 4 | 10 | — |
| BILLING | 3 | 1 | 0 | — |
| **Tổng** | **24** | **6** | **11** | **9** + E2E-01 = 51 luồng |

Toàn bộ 51 luồng đã có API. Trạng thái kiểm thử: `tests/PetSpa.ServerTests` (kịch bản end-to-end theo từng use case) và `tests/PetSpa.UnitTests`.

## 6. Điểm khác bản 3.0 cần biết khi đọc tài liệu cũ

| Bản 3.0 | Hiện tại | Quyết định |
|---|---|---|
| `POST /api/auth/customer/login`, `/staff/login` | `POST /api/auth/login` | D-02 |
| Quầy nhập mật khẩu khách khi tạo hồ sơ | Cấp mã kích hoạt, khách tự đặt mật khẩu | D-03 |
| Không có đăng xuất server | `POST /api/auth/logout` thu hồi token | D-04 |
| `PUT /api/customers/{id}`, `/api/pets/{id}`, `/api/pets/{id}/special-note` | `PATCH /api/customers/{id}`, `/api/pets/{id}` | D-09, D-10 |
| `POST/PUT/DELETE /api/{categories,services,service-options}` | Route lồng `/api/categories/{id}/services`, `/api/services/{id}/options/{optionId}` | D-10 |
| `PUT /api/bookings/{id}`, `/services`, `PATCH /api/booking/{id}` | `PATCH /api/bookings/{id}` gộp | D-09, D-10 |
| `/api/room` | `/api/rooms` | D-09 |
| `PUT /api/staff-shifts/{id}`, `POST …/start`, `…/finish` | `PATCH /api/staff-shifts/{id}` | D-10 |
| `PUT /api/service-sessions/{id}`, `POST …/start`, `…/complete` | `PATCH /api/service-sessions/{id}` | D-10 |
| `PUT /api/invoices/{id}/discount` | `PATCH /api/invoices/{id}` | D-10 |
| `PUT /api/me/notifications/{id}/read` | `PATCH /api/me/notifications/{id}` | D-10 |
| Admin chưa rõ phạm vi | Admin chỉ quản trị nhân sự/ca/tài khoản | D-06 |
| `specialNote` chỉ lễ tân; nhân viên không thấy thú cưng/dịch vụ; ca, phân công cho mọi role; nhân viên gửi nhắc việc; quản lý/admin ghi ca hộ; không có tự đổi mật khẩu/hồ sơ | `specialNote` quầy ghi; nhân viên thấy `care` của phiên được giao; chỉ STAFF được xếp ca/giao việc; nhắc việc chỉ quầy; ca chỉ chính chủ ghi; có AUTH-06 | D-22 |
| OPS-02 DELETE trả 409 nếu còn ca/phiên | Trả 409 khi còn phân công hoặc ca chưa xong | D-13 |
