# PetSpa — Sơ đồ trình tự hệ thống

> Chuyển đổi từ tài liệu PDF *PetSpa / Tài liệu thiết kế / 19.11.2026* (46 trang). Sơ đồ được tái dựng bằng **Mermaid** từ các lời gọi và nhánh trong PDF để có thể chỉnh sửa ngay trong Markdown. Nhận xét, mô tả, trạng thái API và ghi chú được giữ theo tài liệu nguồn. Khi cần đối chiếu chính xác bố cục của sơ đồ, xem PDF gốc.

**Phạm vi:** 30 use case · 5 module nghiệp vụ · 43 sơ đồ (bao gồm quy trình con, đăng nhập khách hàng và luồng E2E).

## Mục lục

**Đăng nhập khách hàng**

- [AUTH-01 — Khách đăng nhập và mở trang cá nhân](#auth-01)

**Khách hàng và thú cưng**

- [CUS-01 — Xem và sửa hồ sơ khách hàng](#cus-01)
- [CUS-02 — Xem và cập nhật hồ sơ thú cưng](#cus-02)
- [CUS-03 — Thêm khách hàng](#cus-03)
- [CUS-04 — Thêm thú cưng cho khách](#cus-04)
- [CUS-05 — Vô hiệu hóa khách hàng hoặc thú cưng](#cus-05)
- [CUS-06 — Đăng nhập tại quầy](#cus-06)

**Danh mục và dịch vụ**

- [RES-01 — Xem và quản lý danh mục dịch vụ](#res-01)
- [RES-02 — Tìm dịch vụ và chọn tùy chọn phù hợp](#res-02)

**Lịch đặt**

- [BOOK-01 — Tạo lịch đặt](#book-01)
- [BOOK-02 — Thay đổi dịch vụ trong lịch đặt](#book-02)
- [BOOK-03 — Cập nhật thông tin lịch đặt](#book-03)
- [BOOK-04 — Hủy lịch đặt tại quầy](#book-04)
- [BOOK-05 — Tìm lịch đặt và mở chi tiết tại quầy](#book-05)
- [BOOK-06 — Cập nhật trạng thái booking](#book-06)
- [BOOK-07 — Xem tổng hợp các lịch đặt](#book-07)

**Phòng và nhân sự**

- [OPS-01 — Quản lý phòng](#ops-01)
- [OPS-02 — Xem, thêm, sửa và ngừng sử dụng nhân viên](#ops-02)

**Ca làm việc**

- [OPS-03 — Xem toàn bộ ca làm](#ops-03)
- [OPS-04 — Tìm ca làm theo tiêu chí](#ops-04)
- [OPS-05 — Tạo ca làm](#ops-05)
- [OPS-06 — Điều chỉnh ca làm](#ops-06)
- [OPS-07 — Hủy ca làm](#ops-07)
- [OPS-08 — Ghi nhận vào ca và kết thúc ca](#ops-08)

**Khả dụng và phiên dịch vụ**

- [OPS-09 — Tra cứu phòng hiện tại hoặc theo khoảng giờ](#ops-09)
- [OPS-10 — Tra nhân viên rảnh hoặc bận theo thời gian](#ops-10)
- [OPS-11 — Tạo nhóm phiên dịch vụ trong Operation](#ops-11)
- [OPS-12 — Điều chỉnh phiên dịch vụ](#ops-12)
- [OPS-13 — Báo sự cố phiên dịch vụ](#ops-13)

**Phân công và thực hiện dịch vụ**

- [OPS-14 — Phân công và tự gửi thông báo lần đầu](#ops-14)
- [OPS-15 — Điều chỉnh phân công](#ops-15)
- [OPS-16 — Hủy phân công](#ops-16)
- [OPS-17 — Nhắc việc và nhận thông báo tự động](#ops-17)
- [OPS-18 — Bắt đầu dịch vụ được giao](#ops-18)
- [OPS-19 — Lễ tân cập nhật ghi chú chăm sóc](#ops-19)
- [OPS-20 — Hoàn tất phiên dịch vụ](#ops-20)
- [OPS-21 — Nhân viên đăng nhập và nhận danh sách việc](#ops-21)
- [OPS-22 — Theo dõi phiên dịch vụ, gom theo booking](#ops-22)

**Hóa đơn và thanh toán**

- [BILL-01 — Tạo hóa đơn](#bill-01)
- [BILL-02 — Áp dụng giảm giá](#bill-02)
- [BILL-03 — Ghi nhận thanh toán](#bill-03)
- [BILL-04 — Tìm và xem hóa đơn](#bill-04)

**Toàn hệ thống**

- [E2E-01 — Từ tiếp nhận đến chốt nhóm phiên và thu tiền](#e2e-01)

## Cách đọc và phạm vi

**Cách đọc.** Đọc từ trên xuống. Mũi tên liền là thao tác hoặc lời gọi, mũi tên nét đứt là dữ liệu trả về. Khung alt/else thể hiện các kết quả loại trừ nhau, opt là thao tác tùy chọn, par/and là các lệnh độc lập có thể chạy song song, loop là thao tác lặp.

**Phạm vi.** 43 sơ đồ bao phủ 30 use case gốc (24 bắt buộc, 6 mở rộng), các quy trình con theo góp ý, đăng nhập khách và luồng tổng hợp. “Quầy” gồm lễ tân và quản lý. OPS-22 tiếp nhận use case theo dõi phiên từ tài liệu gốc. BOOK-07 dành cho danh sách lịch đặt. WPF là thiết kế tích hợp cho client ở repo riêng.

**Trạng thái API.** Bản này đã đối chiếu lại với mã nguồn ngày 09/12/2026 (nhánh `fixing`, sau D-10 trong `docs/decisions.md`). Mọi route trong sơ đồ đã được triển khai, nên nhãn “API đã có” thay cho “Đề xuất”/“Kết hợp” của bản PDF. Route, body và mã phản hồi chi tiết xem `openapi.yaml` và `docs/wpf-client-contract.md`. Các điểm cố ý lệch thiết kế gốc được ghi ở `docs/decisions.md` (D-01 đến D-10).

**Xác thực.** Khách và nhân sự dùng chung `POST /api/auth/login` (D-02), trả accessToken, tokenType, expiresAtUtc, role và user (id, fullName, phone). Auth tra tài khoản trong `petspa_auth.accounts` (D-01), kiểm tra hồ sơ ACTIVE qua Customer hoặc Operation rồi phát JWT có hạn 15 phút, không có refresh token. Sai 5 lần liên tiếp thì tài khoản bị chặn 15 phút nhưng vẫn trả 401 (D-08). `POST /api/auth/logout` thu hồi mọi token cũ (D-04). WPF gửi Bearer cho API cần quyền, khi nhận 401 thì quay lại đăng nhập. Với 403, thông báo thiếu quyền.

**Ranh giới.** Server PetSpa là một ứng dụng ASP.NET Core. Cột module biểu diễn contract nội bộ cùng tiến trình (ví dụ `IBookingModule.MarkPaidAsync`), không phải lời gọi HTTP. Cột PostgreSQL chỉ thể hiện dữ liệu do module tương ứng quản lý. Những truy vấn nội bộ đơn giản được lược bớt khi hợp đồng HTTP là trọng tâm.

**Cập nhật một phần.** Mọi thao tác sửa dùng `PATCH` và chỉ gửi trường cần đổi (D-10). Body rỗng hoặc có trường ngoài hợp đồng trả 400. ID tài nguyên nằm trên URL.

**Quyền hiện hành.** Mỗi route dùng một policy có tên: `FrontDesk`/`CustomerManagement` (receptionist, manager) cho khách hàng, thú cưng, booking, phiên, phân công, hóa đơn (gồm giảm giá) và tra phòng; `Manager` cho ghi danh mục và ghi phòng; `ManagerOrAdmin` cho nhân viên, ca làm và tài khoản nhân viên; `StaffOnly` cho `/api/me/...`, vào/kết thúc ca và bắt đầu/hoàn tất phiên. Khách chỉ đọc và sửa hồ sơ của chính mình (trừ trạng thái), đọc thú cưng và booking của mình. Admin không dùng nghiệp vụ quầy (D-06).

**Quyết định thiết kế.** PENDING là chờ tiếp nhận. CONFIRMED ghi nhận khách đã đến. COMPLETED là booking đã hoàn tất dịch vụ và đủ điều kiện lập hóa đơn. PAID là booking đã được thanh toán xong sau BILL-03. Quầy hủy qua BOOK-04. BOOK-06 chỉ tiếp nhận và chốt dịch vụ. Quầy tải các nhóm phiên dịch vụ mỗi 15 giây, nhân viên thăm dò thông báo mỗi 30 giây. Hai chu kỳ là mặc định đề xuất, có thể cấu hình. Tạm dừng khi rời màn hình tương ứng hoặc đăng xuất, bỏ nhịp nếu lệnh trước chưa xong.

**Tài liệu liên quan.** Use Case, Quy tắc nghiệp vụ và ERD bản 4.0 (09/12/2026), đối chiếu cùng mã nguồn với tài liệu này: `UseCase_v4.md`, `03_Quy_tac_nghiep_vu_v4.md`, `02_ERD_v4.md`. Xem trang cuối để tra cứu thêm mã nguồn đối chiếu.


---


## Đăng nhập khách hàng

<a id="auth-01"></a>
### AUTH-01 — Khách đăng nhập và mở trang cá nhân

**Phân loại / API:** Bổ sung / API đã có  
**Người tham gia:** Khách hàng  
**Trang PDF gốc:** 3/46

Khách nhập số điện thoại và mật khẩu. WPF chỉ bắt đầu tải dữ liệu cá nhân sau khi nhận token.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Khách hàng
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Nhập số điện thoại, mật khẩu và nhấn Đăng<br/>nhập
    P2->>P3: POST /api/auth/login (phone,<br/>password)
    alt Dữ liệu thiếu hoặc sai định dạng
    P3-->>P2: 400 • Thông tin trường cần sửa
    P2-->>P1: Đánh dấu trường lỗi trên biểu mẫu
    else Yêu cầu hợp lệ
    P3->>P4: Tìm tài khoản theo số đăng nhập trong<br/>petspa_auth.accounts
    P4-->>P3: Tài khoản, hash, trạng thái khóa và hồ sơ<br/>khách, hoặc không tìm thấy
    P3->>P3: Auth kiểm tra tài khoản bật, chưa bị chặn,<br/>hồ sơ ACTIVE và đối chiếu mật khẩu
    opt Mật khẩu hợp lệ
    P3->>P4: Ghi last_login_at, nâng cấp hash nếu cần
    P4-->>P3: Số hồ sơ cập nhật
    end
    alt Mật khẩu đúng và đã cập nhật một hồ sơ
    P3->>P3: Phát JWT có role customer và<br/>customer_id
    P3-->>P2: 200 • accessToken, tokenType, expiresAtUtc,<br/>role, user
    par Tải hồ sơ
    P2->>P3: GET /api/customers/{id}
    P3-->>P2: 200 • Thông tin khách hàng
    and Tải danh sách thú cưng
    P2->>P3: GET /api/customers/{id}/pets
    P3-->>P2: 200 • Danh sách thú cưng
    end
    P2-->>P1: Hiển thị hồ sơ và danh sách thú cưng
    else Xác thực thất bại hoặc tài khoản đang bị chặn
    P3-->>P2: 401 • Từ chối đăng nhập (một thông báo chung)
    P2-->>P1: Báo đăng nhập thất bại và giữ màn hình<br/>đăng nhập
    end
    end
```

**Ghi chú thiết kế:**

Khách và nhân sự dùng chung route đăng nhập (D-02). WPF mở màn hình hồ sơ khách khi role là customer. id ở hai lệnh GET là user.id trong kết quả login. WPF gửi Authorization: Bearer &lt;accessToken&gt; cho cả hai. Hai lệnh đọc độc lập. Nếu một lệnh lỗi mạng, giữ phần đã tải và cho thử lại phần lỗi. 200 [] ở danh sách thú cưng hiển thị “Chưa có thú cưng”. Sai mật khẩu 5 lần liên tiếp bị chặn 15 phút nhưng vẫn trả 401 (D-08). Quá giới hạn tần suất trả 429, lỗi kho tài khoản trả 503.

---


## Khách hàng và thú cưng

<a id="cus-01"></a>
### CUS-01 — Xem và sửa hồ sơ khách hàng

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Khách hàng (hồ sơ của mình), lễ tân, quản lý  
**Trang PDF gốc:** 4/46

Khách mở trang cá nhân bằng ID trong phiên. Tại quầy, lễ tân hoặc quản lý chọn khách từ danh sách đang hoạt động.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Khách / Quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    opt Người dùng tại quầy cần chọn khách
    P1->>P2: Mở danh sách khách hàng
    P2->>P3: GET /api/customers?cursor=&pageSize=
    P3-->>P2: 200 • items khách ACTIVE và nextCursor<br/>(items rỗng vẫn là 200)
    end
    P1->>P2: Mở hồ sơ cá nhân hoặc chọn một khách
    P2->>P3: GET /api/customers/{id}
    P3->>P4: Đọc hồ sơ sau khi kiểm tra quyền
    P4-->>P3: Hồ sơ khách hàng
    P3-->>P2: 200 • Hồ sơ / 403 hồ sơ của người khác / 404
    P2-->>P1: Hiển thị thông tin hiện tại
    opt Người dùng sửa và nhấn Lưu
    P1->>P2: Sửa họ tên, liên hệ hoặc thông tin cá nhân
    P2->>P3: PATCH /api/customers/{id} (chỉ các trường đã sửa)
    alt Đúng quyền và dữ liệu hợp lệ
    P3->>P4: Ghi các trường được gửi
    P3-->>P2: 200 • Hồ sơ sau cập nhật
    P2-->>P1: Hiển thị thông tin vừa lưu
    else Có lỗi
    P3-->>P2: 400 body rỗng / 403 sai quyền / 404 thiếu hồ sơ /<br/>409 trùng số điện thoại hoặc email / 422 dữ liệu sai
    P2-->>P1: Giữ nội dung nhập và hiển thị lỗi tương ứng
    end
    end
```

**Ghi chú thiết kế:**

PATCH cập nhật một phần và trả 200 kèm hồ sơ đã lưu (D-09, D-10). Gửi `email: null` để xóa email; trường khác gửi null được coi như không gửi. Danh sách khách dùng phân trang cursor (D-07) và chỉ dành cho lễ tân, quản lý. Khách chỉ đọc và sửa hồ sơ của mình, không được gửi `status` (CUS-05). Trường ảnh đại diện là `avatarUrl`. note trên hồ sơ khách không cập nhật specialNote của thú cưng.

---

<a id="cus-02"></a>
### CUS-02 — Xem và cập nhật hồ sơ thú cưng

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Khách xem thú cưng của mình. Lễ tân và quản lý được sửa hồ sơ theo quyền.  
**Trang PDF gốc:** 5/46

Khách có thể đọc ghi chú chăm sóc trong hồ sơ của thú cưng. Quyền thay đổi specialNote thuộc riêng lễ tân.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Khách / Quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở danh sách rồi chọn thú cưng
    P2->>P3: GET /api/customers/{customerId}/pets
    P3-->>P2: 200 • Danh sách thú cưng
    P2->>P3: GET /api/pets/{id}
    P3-->>P2: 200 • Hồ sơ và ghi chú / 403 thú cưng của<br/>khách khác / 404 không tồn tại
    P2-->>P1: Hiển thị hồ sơ theo quyền
    opt Lễ tân hoặc quản lý sửa hồ sơ
    P1->>P2: Gửi thay đổi
    P2->>P3: PATCH /api/pets/{id} (chỉ các trường đã sửa)
    alt Có trường specialNote và người gọi không phải lễ tân
    P3-->>P2: 403 • Từ chối toàn bộ yêu cầu
    P2-->>P1: Hiển thị hướng dẫn liên hệ lễ tân
    else Người gọi có quyền sửa các trường đã gửi
    P3->>P4: Khóa hồ sơ thú cưng và lưu các trường được gửi
    P3-->>P2: 200 • Hồ sơ đã cập nhật
    P2-->>P1: Hiển thị dữ liệu mới
    else Body rỗng, dữ liệu sai hoặc ghi specialNote cho thú cưng INACTIVE
    P3-->>P2: 400 • Lý do theo trường
    P2-->>P1: Giữ nội dung nhập và hiển thị lỗi
    end
    end
```

**Ghi chú thiết kế:**

PATCH chỉ mở cho lễ tân và quản lý (policy CustomerManagement); khách chỉ đọc. Server kiểm tra role ngay khi body có khóa specialNote, kể cả specialNote = null hoặc đi kèm trường hợp lệ, nên quản lý vẫn sửa được các trường khác (D-06). Gửi specialNote = null để xóa ghi chú. Trường note của khách và note của lịch đặt là dữ liệu riêng.

---

<a id="cus-03"></a>
### CUS-03 — Thêm khách hàng

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 6/46

Tạo hồ sơ khách ACTIVE. Quầy không nhập mật khẩu: khách tự đặt mật khẩu bằng mã kích hoạt do quầy cấp (D-03).

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Khách hàng
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Nhập họ tên, số điện thoại và thông tin<br/>cá nhân rồi nhấn Tạo
    P2->>P3: POST /api/customers
    alt Dữ liệu không hợp lệ
    P3-->>P2: 422 • Lỗi theo trường
    P2-->>P1: Giữ biểu mẫu để sửa
    else Dữ liệu hợp lệ
    P3->>P4: Lưu khách ACTIVE (unique theo số điện thoại<br/>và email đã chuẩn hóa)
    alt Đã có khách dùng số hoặc email này
    P3-->>P2: 409 • Số điện thoại hoặc email đã tồn tại
    P2-->>P1: Cho phép mở hồ sơ đã có
    else Số điện thoại mới
    P3-->>P2: 201 • Hồ sơ khách và Location
    P2-->>P1: Mở hồ sơ vừa tạo, cho phép thêm thú cưng
    opt Khách muốn dùng tài khoản trực tuyến
    P1->>P2: Cấp mã kích hoạt cho khách đã xác minh
    P2->>P3: POST /api/auth/customers/{customerId}/activation
    P3-->>P2: 200 • Mã kích hoạt hiệu lực 15 phút
    P2-->>P1: Hiển thị mã để đưa cho khách
    P0->>P3: POST /api/auth/register (mã, số điện thoại,<br/>mật khẩu)
    P3->>P4: Tạo tài khoản trong petspa_auth.accounts
    P3-->>P0: 201 đã đăng ký / 400 mã sai hoặc hết hạn /<br/>409 hồ sơ đã có tài khoản
    end
    end
    end
```

**Ghi chú thiết kế:**

Số điện thoại hoặc email trùng được xử lý bằng 409. Khi người dùng chọn mở hồ sơ cũ, WPF dùng danh sách của CUS-01 để tìm và mở khách tương ứng. Mã kích hoạt gắn với mã khách và số điện thoại; nhân viên quầy không biết mật khẩu của khách (D-03). Sau khi đăng ký, khách đăng nhập theo AUTH-01.

---

<a id="cus-04"></a>
### CUS-04 — Thêm thú cưng cho khách

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 7/46

Tại hồ sơ khách đang hoạt động, tạo thú cưng và nối đúng chủ sở hữu.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn Thêm thú cưng, nhập tên, loài và thông<br/>số
    P2->>P3: POST /api/customers/{customerId}/pets
    P3->>P3: Kiểm tra dữ liệu và quyền ghi specialNote
    alt Có specialNote và người gọi không phải lễ tân
    P3-->>P2: 403 • Từ chối tạo và ghi chú
    P2-->>P1: Hướng dẫn liên hệ lễ tân
    else Yêu cầu hợp lệ và chủ đang ACTIVE
    P3->>P4: Khóa hồ sơ chủ (FOR SHARE) và tạo thú cưng
    P3-->>P2: 201 • Thú cưng mới và Location
    P2-->>P1: Thêm thú cưng vào danh sách trên màn hình
    else Sai dữ liệu hoặc khách không hợp lệ
    P3-->>P2: 400 khách INACTIVE hoặc gửi thừa customerId /<br/>404 thiếu khách / 422 dữ liệu sai
    P2-->>P1: Hiển thị lý do và giữ biểu mẫu
    end
```

**Ghi chú thiết kế:**

Mã khách chỉ lấy từ customerId trên URL; body không còn trường customersId/customerId và gửi thừa trả 400 (D-10). POST chỉ mở cho lễ tân và quản lý (policy CustomerManagement), đúng vai trò của CUS-04.

---

<a id="cus-05"></a>
### CUS-05 — Vô hiệu hóa khách hàng hoặc thú cưng

**Phân loại / API:** Mở rộng / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 8/46

Ngừng sử dụng một hồ sơ và giữ lại lịch sử booking đã gắn với hồ sơ đó.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn hồ sơ và xác nhận ngừng hoạt động
    alt Vô hiệu hóa khách
    P2->>P3: PATCH /api/customers/{id}<br/>{"status":"INACTIVE"}
    P3->>P4: Cập nhật trạng thái khách và đổi AccessStamp
    P3-->>P2: 200 • Hồ sơ khách INACTIVE
    else Vô hiệu hóa thú cưng
    P2->>P3: PATCH /api/pets/{id} {"status":"INACTIVE"}
    P3->>P4: Cập nhật trạng thái thú cưng
    P3-->>P2: 200 • Hồ sơ thú cưng INACTIVE
    end
    P2-->>P1: Đánh dấu hồ sơ đã ngừng hoạt động
```

**Ghi chú thiết kế:**

Chỉ lễ tân và quản lý được đổi trạng thái: khách gửi status trên hồ sơ của mình nhận 403, còn PATCH thú cưng chỉ mở cho CustomerManagement. Đổi trạng thái khách làm mới AccessStamp nên mọi token cũ của khách hết hiệu lực ngay (D-04); login cũng kiểm tra ACTIVE. Contract đặt lịch (`GetBookingCustomerAsync`) yêu cầu cả khách và thú cưng ACTIVE.

---

<a id="cus-06"></a>
### CUS-06 — Đăng nhập tại quầy

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 9/46

Cùng API đăng nhập nội bộ với nhân viên thực hiện dịch vụ. Sau xác thực, quầy có thể mở màn hình tiếp nhận khách.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn đăng nhập nội bộ, nhập điện thoại và<br/>mật khẩu
    P2->>P3: POST /api/auth/login (phone,<br/>password)
    P3->>P4: Tra tài khoản trong petspa_auth.accounts và hồ sơ<br/>nhân viên ACTIVE trong Operation
    P4-->>P3: Tài khoản, hash, role
    alt Xác thực và ghi nhận thành công
    P3->>P4: Ghi last_login_at, đặt lại bộ đếm sai,<br/>nâng cấp hash nếu cần
    P4-->>P3: Đã cập nhật tài khoản
    P3-->>P2: 200 • JWT, thời hạn, role, user
    P2-->>P1: Mở màn hình tiếp nhận theo role
    P2->>P3: GET /api/customers (Bearer)
    P3-->>P2: 200 • items khách ACTIVE và nextCursor
    P2-->>P1: Hiển thị danh sách hoặc trạng thái chưa có<br/>khách
    else Từ chối đăng nhập
    P3-->>P2: 400 biểu mẫu sai / 401 thông tin đăng nhập<br/>không hợp lệ hoặc tài khoản bị chặn
    P2-->>P1: Yêu cầu kiểm tra thông tin
    end
```

**Ghi chú thiết kế:**

Khách và nhân sự dùng chung `POST /api/auth/login` (D-02); WPF chọn màn hình theo role trả về. Token chứa sub, account_type, role và staff_id. Role lấy từ server. Chỉ receptionist và manager mở màn hình quầy; admin dùng cùng route nhưng vào màn hình quản trị nhân viên, ca và tài khoản, và nhận 403 ở API khách hàng (D-06).

---


## Danh mục và dịch vụ

<a id="res-01"></a>
### RES-01 — Xem và quản lý danh mục dịch vụ

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Quản lý (đọc và ghi), khách hàng (chỉ xem)  
**Trang PDF gốc:** 10/46

Chọn danh mục, dịch vụ hoặc tùy chọn giá. Mỗi cấp có cùng mẫu thao tác quản lý.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quản lý / Khách
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở danh mục dịch vụ
    P2->>P3: GET /api/categories?cursor=&pageSize=
    P3-->>P2: 200 • items danh mục, trạng thái và nextCursor
    P2-->>P1: Hiển thị danh mục
    opt Quản lý chỉnh danh mục, dịch vụ hoặc tùy chọn
    P1->>P2: Chọn đối tượng và thao tác
    alt Thêm mới
    P2->>P3: POST {tập cha}
    P3->>P4: Kiểm tra và tạo bản ghi
    P3-->>P2: 201 • Đối tượng mới
    else Chỉnh sửa
    P2->>P3: PATCH {đối tượng} (chỉ trường đã sửa)
    P3->>P4: Lưu trường đã sửa
    P3-->>P2: 200 • Đối tượng sau cập nhật
    else Ngừng cung cấp
    P2->>P3: DELETE {đối tượng}
    P3->>P4: Đặt trạng thái INACTIVE
    P3-->>P2: 204 • Đã ngừng cung cấp
    end
    P2-->>P1: Cập nhật danh mục hoặc báo lỗi 400 nhập liệu,<br/>403 sai quyền, 404, 409 trùng tên
    end
```

**Ghi chú thiết kế:**

Route theo D-10: danh mục `POST /api/categories`, `PATCH|DELETE /api/categories/{id}`; dịch vụ tạo và liệt kê qua `/api/categories/{categoryId}/services`, sửa/xóa qua `/api/services/{id}`; tùy chọn qua `/api/services/{serviceId}/options` và `/api/services/{serviceId}/options/{optionId}` (tùy chọn thuộc dịch vụ khác trả 404). ID cha lấy từ URL, gửi thừa trong body trả 400. Các GET là công khai. Endpoint ghi dùng policy Manager, đúng quyền trong use case. DELETE là xóa mềm, giữ lịch sử booking.

---

<a id="res-02"></a>
### RES-02 — Tìm dịch vụ và chọn tùy chọn phù hợp

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Khách hàng, lễ tân, quản lý  
**Trang PDF gốc:** 11/46

Tra cứu theo danh mục và từ khóa. Chọn tùy chọn theo loài, khoảng cân nặng, thời lượng và giá.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Người tra cứu
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn danh mục và nhập tên dịch vụ
    P2->>P3: GET /api/services?categoryId={id}&<br/>keyword={text}&activeOnly=true
    P3->>P4: Tìm tên dịch vụ trong danh mục
    P4-->>P3: Các dịch vụ phù hợp
    P3-->>P2: 200 • items và nextCursor
    alt Có dịch vụ
    P2-->>P1: Hiển thị danh sách để chọn
    P1->>P2: Chọn dịch vụ
    P2->>P3: GET /api/services/{serviceId}/options?<br/>species=&weight=&activeOnly=true
    P3-->>P2: 200 • Loài, cân nặng, thời lượng, đơn giá,<br/>trạng thái
    P2-->>P1: Hiển thị tùy chọn phù hợp với thú cưng
    else Danh sách rỗng
    P2-->>P1: Báo chưa tìm thấy, cho đổi bộ lọc
    end
```

**Ghi chú thiết kế:**

Mặc định GET trả cả dữ liệu INACTIVE cho màn hình quản lý. Màn hình chọn để đặt lịch gửi `activeOnly=true` để chỉ nhận dữ liệu ACTIVE cùng các cấp cha ACTIVE, và lọc tùy chọn theo `species`, `weight` của thú cưng. Danh sách dịch vụ phân trang bằng cursor; danh sách tùy chọn trả mảng (D-07). Khi ghi booking, server kiểm tra lại trạng thái, loài, cân nặng và lấy đơn giá qua Resource Contract.

---


## Lịch đặt

<a id="book-01"></a>
### BOOK-01 — Tạo lịch đặt

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 12/46

Quầy đã chọn khách, thú cưng, giờ hẹn và ít nhất một tùy chọn dịch vụ qua CUS-01/02 và RES-02.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Module Customer
    participant P5 as Module Resource
    P1->>P2: Chọn thú cưng, giờ và dịch vụ,<br/>nhấn Đặt lịch
    P2->>P3: POST /api/bookings
    P3->>P3: Kiểm tra ID, bookingTime UTC không ở<br/>quá khứ và danh sách tùy chọn
    P3->>P4: GetBookingCustomerAsync(customerId, petId)
    P4-->>P3: Khách và thú cưng nếu đúng cặp và cả hai<br/>ACTIVE
    P3->>P5: GetActiveServiceOptionsAsync(serviceOptionIds)
    P5-->>P3: Các tùy chọn đặt được cùng đơn giá
    alt Đúng chủ, tùy chọn hợp lệ, đúng loài và cân nặng
    P3->>P3: Chụp họ tên và số liên hệ của khách<br/>vào booking
    P3->>P3: Lưu booking PENDING và các dòng<br/>dịch vụ
    P3-->>P2: 201 • Mã lịch, trạng thái, chi tiết<br/>và giá
    P2-->>P1: Mở phiếu đặt lịch
    else Không hợp lệ
    P3-->>P2: 400 dữ liệu sai theo trường / 403 người gọi<br/>không phải lễ tân hoặc quản lý
    P2-->>P1: Yêu cầu chọn lại khách, thú cưng<br/>hoặc dịch vụ
    end
```

**Ghi chú thiết kế:**

Booking lưu bản sao họ tên và số điện thoại liên hệ (contactName, contactPhone) để BOOK-03 có thể thay đổi riêng cho lịch này. WPF gửi customerId, petId, bookingTime ở UTC (cho phép lệch 5 phút), serviceOptionIds và note. Mỗi tùy chọn phải đúng loài của thú cưng và, nếu thú cưng đã có cân nặng, nằm trong khoảng cân nặng của tùy chọn. Server lưu giá từng tùy chọn vào booking.booking_details.unit_price. Phòng và nhân viên được bố trí khi bàn giao ở OPS-11.

---

<a id="book-02"></a>
### BOOK-02 — Thay đổi dịch vụ trong lịch đặt

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 13/46

Cho thay dịch vụ ở PENDING hoặc CONFIRMED trước mốc bàn giao nhóm phiên. WPF gửi toàn bộ danh sách muốn giữ trong trường serviceOptionIds của PATCH booking.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở lịch và chỉnh dịch vụ
    P2->>P3: GET /api/bookings/{id}
    P3-->>P2: 200 • Chi tiết lịch và các tùy chọn đang chọn
    P1->>P2: Xác nhận danh sách mới
    P2->>P3: PATCH /api/bookings/{id}<br/>{"serviceOptionIds":[...]}
    P3->>P4: Khóa lịch, đọc trạng thái và các dòng hiện tại
    P3->>P3: Chặn thay danh sách sau mốc bàn giao
    alt Lịch cho sửa và dữ liệu hợp lệ
    P3->>P3: Kiểm tra chủ thú cưng và các tùy<br/>chọn ACTIVE
    P3->>P4: Giữ dòng cũ, bỏ dòng được phép, thêm<br/>dòng mới
    P3-->>P2: 200 • Lịch và danh sách dịch vụ mới
    P2-->>P1: Hiển thị danh sách và giá đã lưu
    else Không thể thay
    P3-->>P2: 409 sai trạng thái, đã bàn giao hoặc bỏ dòng<br/>đang làm / 400 danh sách sai
    P2-->>P1: Giữ lựa chọn để sửa hoặc tải lại lịch
    end
```

**Ghi chú thiết kế:**

Server giữ giá của dòng cũ và lấy giá hiện tại cho dòng thêm mới. Lịch PENDING được bỏ dòng; lịch CONFIRMED (đã check-in) chỉ được thêm dòng, bỏ dòng → 409 (D-24). Sau bàn giao, tập dòng được cố định: dịch vụ không thực hiện được thì báo sự cố qua OPS-13. Cùng PATCH có thể kèm trường thông tin (BOOK-03) và status (BOOK-06); server chạy theo thứ tự thông tin → dịch vụ → trạng thái trong một giao dịch, một phần lỗi thì không lưu phần nào (D-10).

---

<a id="book-03"></a>
### BOOK-03 — Cập nhật thông tin lịch đặt

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 14/46

Tách việc sửa giờ hẹn, liên hệ và ghi chú khỏi các thao tác thay dịch vụ, xác nhận và hủy lịch.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở lịch và chọn sửa thông tin
    P2->>P3: GET /api/bookings/{id}
    P3-->>P2: 200 • Giờ hẹn, họ tên, số liên hệ, ghi chú
    P1->>P2: Sửa thông tin và nhấn Lưu
    P2->>P3: PATCH /api/bookings/{id} (chỉ các trường<br/>thông tin đã sửa)
    P3->>P3: Chỉ nhận trường trong hợp đồng và kiểm<br/>tra quyền
    alt Body rỗng hoặc có checkIn, checkOut, customerId, petId<br/>hay trường ngoài hợp đồng
    P3-->>P2: 400 • Trường ngoài hợp đồng
    else Lịch PENDING và thông tin hợp lệ
    P3->>P4: Lưu thông tin lịch và bản sao liên hệ
    P3-->>P2: 200 • Booking đã cập nhật
    else Lịch đã tiếp nhận, đóng hoặc dữ liệu sai
    P3-->>P2: 409 sai trạng thái / 400 dữ liệu sai
    end
    P2-->>P1: Hiển thị lịch mới hoặc lý do cần sửa
```

**Ghi chú thiết kế:**

Phần thông tin của PATCH gồm bookingTime, contactName, contactPhone, note; gửi `note: null` để xóa ghi chú. Tên và số điện thoại là bản sao liên hệ của riêng booking, khởi tạo từ hồ sơ khách khi tạo lịch. Cùng route nhận thêm serviceOptionIds (BOOK-02) và status (BOOK-06), thay cho `PUT /api/bookings/{id}` và `PUT /api/bookings/{id}/services` cũ (D-10).

---

<a id="book-04"></a>
### BOOK-04 — Hủy lịch đặt tại quầy

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 15/46

Quầy chỉ hủy lịch chưa check-in (PENDING). Lịch đã check-in (CONFIRMED) không hủy được (D-24); dịch vụ không thực hiện được thì báo sự cố ở OPS-13 rồi chốt ở BOOK-06.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn lịch PENDING và xác nhận hủy
    P2->>P3: DELETE /api/bookings/{id}
    P3->>P4: Khóa lịch và đọc trạng thái
    alt PENDING
    P3->>P4: Hủy lịch cùng các dòng dịch vụ và lưu thời<br/>điểm, người hủy
    P3-->>P2: 204 • Đã hủy lịch
    else Lặp yêu cầu với lịch đã CANCELLED
    P3-->>P2: 204 • Đã hủy
    else CONFIRMED (đã check-in) hoặc COMPLETED
    P3-->>P2: 409 • Lịch đã check-in không được hủy
    end
    P2-->>P1: Cập nhật danh sách hoặc hiển thị lý do
```

**Ghi chú thiết kế:**

Booking khóa lịch và ghi CANCELLED đúng một lần. Lịch PENDING chưa bàn giao nên không có phiên cần đối soát. WPF chỉ bật nút hủy khi lịch PENDING.

---

<a id="book-05"></a>
### BOOK-05 — Tìm lịch đặt và mở chi tiết tại quầy

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 16/46

Tìm booking theo ngày, trạng thái, mã khách hoặc số liên hệ đã lưu trên lịch. Nhân viên phòng mở công việc từ danh sách phiên được giao.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Nhập tiêu chí và nhấn Tìm
    P2->>P3: GET /api/bookings?date={date}&status={status}&<br/>customerId={id}&contactPhone={phone}
    P3->>P4: Tìm trong dữ liệu booking và phân trang
    P3-->>P2: 200 • items và nextCursor / 400 bộ lọc sai
    alt Có lịch phù hợp
    P2-->>P1: Hiển thị lịch, tên khách, giờ hẹn và trạng thái
    P1->>P2: Chọn một lịch
    P2->>P3: GET /api/bookings/{id}
    P3->>P4: Kiểm tra quyền và đọc booking cùng các<br/>dòng dịch vụ
    P3-->>P2: 200 • Thông tin chi tiết
    P2-->>P1: Mở phiếu đặt lịch
    else Danh sách rỗng
    P2-->>P1: Hiển thị chưa tìm thấy lịch
    end
```

**Ghi chú thiết kế:**

Mọi bộ lọc là tùy chọn; date là ngày UTC. API tìm kiếm chỉ mở cho lễ tân và quản lý (policy FrontDesk). GET chi tiết mở cho mọi tài khoản đã đăng nhập nhưng service chỉ trả lịch của chính khách đó, còn lại 403. Thứ tự sắp xếp giống BOOK-07.

---

<a id="book-06"></a>
### BOOK-06 — Cập nhật trạng thái booking

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 17/46

Khi khách đến, quầy xác nhận tiếp nhận. Khi nhóm phiên kết thúc, quầy chốt booking để Billing có thể lập hóa đơn. Hai thao tác dùng cùng một PATCH, mỗi yêu cầu chỉ gửi trường status.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn thao tác trên booking
    alt Khách đã đến tiệm
    P2->>P3: PATCH /api/bookings/{id}<br/>{"status":"confirmed"}
    P3->>P4: Khóa booking và đọc các dòng dịch vụ
    alt PENDING và có dịch vụ hợp lệ
    P3->>P4: Ghi CONFIRMED và thời điểm tiếp nhận
    P3-->>P2: 200 • Booking đã tiếp nhận
    else Đã CONFIRMED
    P3-->>P2: 200 • Trả thời điểm tiếp nhận đã ghi
    else Sai trạng thái hoặc thiếu dịch vụ
    P3-->>P2: 409 • Chưa thể tiếp nhận
    end
    else Quầy chốt nhóm sau bàn giao
    P2->>P3: PATCH /api/bookings/{id}<br/>{"status":"completed"}
    P3->>P4: Khóa booking, đối chiếu mốc bàn giao và đủ<br/>các dòng
    alt CONFIRMED, mọi dòng đã kết thúc và ít nhất một dòng COMPLETED
    P3->>P4: Ghi booking COMPLETED
    P3-->>P2: 200 • Booking đã chốt
    else Đã COMPLETED
    P3-->>P2: 200 • Trả kết quả đã chốt
    else Sai trạng thái, thiếu dòng hoặc còn việc
    P3-->>P2: 409 • Chưa thể chốt
    end
    end
    P2-->>P1: Hiển thị kết quả hoặc lý do cần xử lý
```

**Ghi chú thiết kế:**

Route là `PATCH /api/bookings/{id}`; route số ít cũ `PATCH /api/booking/{id}` đã gỡ (D-09). status chỉ nhận confirmed hoặc completed; gửi lại đúng trạng thái hiện tại trả 200 mà không ghi. Gọi cùng BILL-01. Khi chốt nhóm, chỉ lập hóa đơn sau khi PATCH completed thành công. Nếu mất phản hồi từ Billing, chỉ gửi lại BILL-01. Lần PATCH confirmed lúc khách đến kết thúc tại bước tiếp nhận. Hủy lịch qua BOOK-04. Chỉ Billing được yêu cầu paid ở BILL-03.

---

<a id="book-07"></a>
### BOOK-07 — Xem tổng hợp các lịch đặt

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 18/46

Mở danh sách booking của quầy theo quyền. Lần tải đầu không cần nhập tiêu chí. Người dùng có thể phân trang hoặc mở phiếu chi tiết.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở màn hình Tất cả lịch đặt
    P2->>P3: GET /api/bookings
    P3->>P4: Lấy trang đầu các lịch theo quyền và thứ tự<br/>ưu tiên trạng thái
    P4-->>P3: Lịch, khách, thú cưng, giờ hẹn và trạng thái
    P3-->>P2: 200 • items và nextCursor
    P2-->>P1: Hiển thị danh sách hoặc trạng thái rỗng
    opt Xem trang sau
    P1->>P2: Chọn Xem thêm
    P2->>P3: GET /api/bookings?cursor={nextCursor}
    P3-->>P2: 200 • Trang kế tiếp
    P2-->>P1: Nối các lịch vào danh sách
    end
    opt Mở chi tiết
    P1->>P2: Chọn một lịch
    P2->>P3: GET /api/bookings/{id}
    P3-->>P2: 200 • Phiếu đặt lịch
    P2-->>P1: Hiển thị chi tiết lịch
    end
```

**Ghi chú thiết kế:**

Ưu tiên hiển thị: completed → confirmed → paid → pending → cancelled. Server sắp xếp trước khi phân trang, tiếp theo là bookingTime tăng dần (giờ trống xếp cuối) và id tăng dần. Cursor mang đủ ba khóa sắp xếp. BOOK-05 dùng cùng thứ tự khi có bộ lọc.

---


## Phòng và nhân sự

<a id="ops-01"></a>
### OPS-01 — Quản lý phòng

**Phân loại / API:** Mở rộng / API đã có  
**Người tham gia:** Quản lý  
**Trang PDF gốc:** 19/46

Khai báo phòng, sửa tên/loại phòng hoặc đưa phòng vào bảo trì. OPS-09 mô tả tra cứu phòng tại thời điểm hiện tại và theo khoảng giờ.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quản lý
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở danh sách phòng
    P2->>P3: GET /api/rooms?cursor=&pageSize=
    P3-->>P2: 200 • items phòng, loại phòng, trạng thái<br/>và nextCursor
    P1->>P2: Chọn thêm phòng hoặc sửa phòng đã có
    alt Phòng mới
    P2->>P3: POST /api/rooms
    P3->>P4: Ghi tên, loại và trạng thái phòng
    P3-->>P2: 201 • Phòng mới / 400 dữ liệu sai
    else Sửa phòng hoặc chuyển MAINTENANCE
    P2->>P3: PATCH /api/rooms/{id} (chỉ trường đã sửa)
    P3->>P4: Kiểm tra các phiên bị ảnh hưởng trước khi<br/>lưu
    P3-->>P2: 200 phòng sau cập nhật / 400 body rỗng /<br/>404 / 409 nếu còn phiên xung đột
    end
    P2-->>P1: Hiển thị phòng vừa lưu hoặc yêu cầu bố trí<br/>lại phiên
```

**Ghi chú thiết kế:**

Tiền tố là `/api/rooms`; `/api/room` cũ đã gỡ (D-09). Tạo phòng trả 201 kèm `Location` tới `GET /api/rooms/{id}`; `roomName`, `roomType` bắt buộc, trùng tên trả 409. Xem danh sách mở cho lễ tân và quản lý, ghi phòng chỉ cho quản lý (policy Manager). Khi đổi trạng thái, server kiểm tra phiên đang dùng phòng để quản lý có thể sắp xếp lại trước khi ngừng sử dụng.

---

<a id="ops-02"></a>
### OPS-02 — Xem, thêm, sửa và ngừng sử dụng nhân viên

**Phân loại / API:** Mở rộng / API đã có  
**Người tham gia:** Quản lý  
**Trang PDF gốc:** 20/46

Chọn một hàng để xem chi tiết nhân viên bằng ID. DELETE vô hiệu hóa tài khoản và giữ hồ sơ, lịch sử phân công.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quản lý
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở màn hình nhân viên
    P2->>P3: GET /api/staff?cursor=&pageSize=
    P3-->>P2: 200 • items nhân viên và nextCursor
    alt Xem chi tiết
    P1->>P2: Chọn nhân viên
    P2->>P3: GET /api/staff/{id}
    P3-->>P2: 200 • Hồ sơ, chức danh, vai trò, trạng thái /<br/>404 thiếu hồ sơ
    else Thêm
    P2->>P3: POST /api/staff
    P3-->>P2: 201 • Hồ sơ mới
    opt Cấp tài khoản đăng nhập
    P2->>P3: POST /api/auth/staff-accounts (staffId, mật khẩu)
    P3-->>P2: 201 đã cấp / 409 hồ sơ ngừng hoạt động,<br/>đã có tài khoản hoặc trùng số
    end
    else Sửa
    P2->>P3: PATCH /api/staff/{id} (chỉ trường đã sửa)
    P3-->>P2: 200 • Hồ sơ sau cập nhật / 400 body rỗng / 409
    else Ngừng sử dụng
    P1->>P2: Xác nhận ngừng sử dụng nhân viên
    P2->>P3: DELETE /api/staff/{id}
    P3->>P4: Kiểm tra phân công, ca và đặt INACTIVE nếu<br/>được phép
    P3-->>P2: 204 đã vô hiệu hóa / 409 còn công việc cần<br/>bố trí
    end
    P2-->>P1: Hiển thị kết quả thao tác
```

**Ghi chú thiết kế:**

Quản lý và admin dùng các route này (policy ManagerOrAdmin, D-06). Hồ sơ nhân viên không chứa mật khẩu: tài khoản đăng nhập được cấp riêng qua `POST /api/auth/staff-accounts`, đổi mật khẩu hoặc khóa/mở qua `PATCH /api/auth/staff-accounts/{staffId}` (D-01, D-03). Quản lý chỉ được cấp các role trong phạm vi quyền của mình. PATCH nhận `note: null` để xóa ghi chú. DELETE trả 409 khi còn phiên hoặc ca cần bố trí lại, trả 204 khi đã INACTIVE. Login kiểm tra hồ sơ ACTIVE và tài khoản đang bật.

---


## Ca làm việc

<a id="ops-03"></a>
### OPS-03 — Xem toàn bộ ca làm

**Phân loại / API:** Mở rộng / API đã có  
**Người tham gia:** Quản lý  
**Trang PDF gốc:** 21/46

Mở bảng ca theo trang, gồm ca đã xếp, đang làm, hoàn tất và đã hủy.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quản lý
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở bảng ca làm
    P2->>P3: GET /api/staff-shifts
    P3->>P4: Lấy danh sách ca theo trang và quyền
    P4-->>P3: Ngày, giờ, nhân viên, trạng thái
    P3-->>P2: 200 • items và nextCursor
    P2-->>P1: Hiển thị toàn bộ danh sách theo trang hoặc<br/>trạng thái rỗng
    opt Người dùng chuyển trang
    P2->>P3: GET /api/staff-shifts?cursor={nextCursor}
    P3-->>P2: 200 • Trang tiếp theo
    P2-->>P1: Hiển thị thêm ca
    end
```

**Ghi chú thiết kế:**

Các quy trình OPS-04 đến OPS-08 lần lượt mô tả lọc, tạo, sửa, hủy và ghi nhận vào/kết thúc ca. StaffShiftStatus gồm SCHEDULED, WORKING, COMPLETED, CANCELLED. Xem, tạo và hủy ca dành cho quản lý và admin (policy ManagerOrAdmin, D-06). Nhân viên xem ca của mình qua `GET /api/me/staff-shifts`.

---

<a id="ops-04"></a>
### OPS-04 — Tìm ca làm theo tiêu chí

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Quản lý  
**Trang PDF gốc:** 22/46

Lọc bảng ca theo ngày, nhân viên hoặc trạng thái. Chỉ gửi các tiêu chí người dùng đã chọn.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quản lý
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn ngày, nhân viên hoặc trạng thái<br/>WORKING
    P2->>P3: GET /api/staff-shifts?date={date}&<br/>staffId={id}&status={status}
    P3->>P4: Lọc theo các tiêu chí đã gửi
    P4-->>P3: Các ca phù hợp
    P3-->>P2: 200 • Trang kết quả hoặc 400 nếu bộ lọc sai
    P2-->>P1: Hiển thị các ca tìm được hoặc lỗi bộ lọc
```

**Ghi chú thiết kế:**

Trả 200 với items rỗng khi chưa có ca khớp. Khi bộ lọc thay đổi, WPF bắt đầu lại từ trang đầu.

---

<a id="ops-05"></a>
### OPS-05 — Tạo ca làm

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Quản lý  
**Trang PDF gốc:** 23/46

Tạo ca cho nhân viên ACTIVE theo ngày và giờ tại tiệm.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quản lý
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn nhân viên, ngày, giờ bắt đầu và kết<br/>thúc
    P2->>P3: POST /api/staff-shifts
    P3->>P4: Kiểm tra nhân viên và các ca giao khoảng
    alt Ca hợp lệ
    P3->>P4: Lưu ca SCHEDULED
    P3-->>P2: 201 • Ca làm mới
    else Dữ liệu sai hoặc trùng lịch
    P3-->>P2: 400 khoảng giờ sai / 409 trùng ca
    end
    P2-->>P1: Hiển thị kết quả trên lịch ca
```

**Ghi chú thiết kế:**

Ca mới bắt đầu ở SCHEDULED. Server kiểm tra khoảng giờ trên cùng ngày và ca trùng của cùng nhân viên ngay lúc ghi.

---

<a id="ops-06"></a>
### OPS-06 — Điều chỉnh ca làm

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Quản lý  
**Trang PDF gốc:** 24/46

Sửa ngày hoặc giờ của ca SCHEDULED và kiểm tra các phân công đang dựa vào ca đó.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quản lý
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở ca đã xếp và sửa ngày hoặc giờ
    P2->>P3: PATCH /api/staff-shifts/{id}<br/>(shiftDate, startTime, endTime đã sửa)
    P3->>P4: Kiểm tra trạng thái, ca trùng và các phiên đã<br/>giao
    alt SCHEDULED và đáp ứng các phân công
    P3->>P4: Lưu thời gian mới
    P3-->>P2: 200 • Ca đã cập nhật
    else Body rỗng hoặc gửi kèm status
    P3-->>P2: 400 • Trường không hợp lệ
    else Đã vào ca hoặc có xung đột
    P3-->>P2: 409 • Lý do xung đột
    end
    P2-->>P1: Hiển thị ca vừa sửa hoặc phiên cần bố trí lại
```

**Ghi chú thiết kế:**

Chỉ quản lý hoặc admin được sửa lịch ca. Không gửi lịch ca cùng status trong một request (400), vì vào/kết thúc ca là thao tác của OPS-08 (D-10). Giữ mốc bắt đầu thực tế của ca WORKING. Khi ca mới khiến nhân viên mất khả dụng cho một phiên đã giao, trả 409 để quản lý bố trí lại.

---

<a id="ops-07"></a>
### OPS-07 — Hủy ca làm

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Quản lý  
**Trang PDF gốc:** 25/46

Ngừng sử dụng một ca chưa bắt đầu bằng DELETE. Lịch sử nhân viên vẫn tra cứu được ca đã hủy.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quản lý
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn ca và xác nhận Hủy
    P2->>P3: DELETE /api/staff-shifts/{id}
    P3->>P4: Đọc trạng thái và các phân công bị ảnh<br/>hưởng
    alt SCHEDULED đủ điều kiện hoặc đã CANCELLED
    P3->>P4: Đặt CANCELLED nếu đây là lần hủy đầu
    P3-->>P2: 204 • Đã hủy
    else Đang làm, đã hoàn tất hoặc còn phân công
    P3-->>P2: 409 • Ca chưa thể hủy
    end
    P2-->>P1: Làm mới bảng ca hoặc hiển thị lý do
```

**Ghi chú thiết kế:**

Chỉ hủy ca SCHEDULED không còn phân công cần ca đó. Ca WORKING kết thúc qua quy trình OPS-08 để giữ giờ thực tế.

---

<a id="ops-08"></a>
### OPS-08 — Ghi nhận vào ca và kết thúc ca

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Nhân viên của ca, quản lý được phép ghi nhận  
**Trang PDF gốc:** 26/46

Vòng đời ca là SCHEDULED → WORKING → COMPLETED. Từ SCHEDULED cũng có thể chuyển CANCELLED qua DELETE. Vào ca và kết thúc ca dùng cùng `PATCH /api/staff-shifts/{id}` với status (D-10).

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Client WPF
    participant P2 as Server PetSpa
    participant P3 as PostgreSQL
    P1->>P2: PATCH /api/staff-shifts/{id}<br/>{"status":"WORKING"}
    P2->>P3: Kiểm tra quyền và trạng thái, ghi WORKING<br/>cùng giờ vào
    P2-->>P1: 200 • Ca đang làm / 403 sai người / 409 sai<br/>trạng thái
    P1-->>P1: Hiển thị trạng thái ca
    opt Khi kết thúc ca WORKING
    P1->>P2: PATCH /api/staff-shifts/{id}<br/>{"status":"COMPLETED"}
    P2->>P3: Kiểm tra phiên còn làm, ghi COMPLETED và<br/>giờ ra
    P2-->>P1: 200 • Ca hoàn tất / 409 còn phiên đang làm
    P1-->>P1: Hiển thị kết quả kết thúc ca
    end
```

**Ghi chú thiết kế:**

Route mở cho mọi tài khoản nhân sự (policy StaffOnly); service kiểm tra người gọi sở hữu ca hoặc có quyền quản lý, sai thì 403. WORKING phản ánh nhân viên thực sự vào ca. Giờ server ghi nhận một lần cho mỗi mốc. Lặp đúng thao tác (ca đã WORKING hoặc đã COMPLETED) trả 200 với kết quả đã ghi.

---


## Khả dụng và phiên dịch vụ

<a id="ops-09"></a>
### OPS-09 — Tra cứu phòng hiện tại hoặc theo khoảng giờ

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 27/46

Tra ngay dùng đồng hồ server. Khi bố trí cho cả dịch vụ, quầy truyền giờ bắt đầu và kết thúc để kiểm tra phòng suốt khoảng đó.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn danh sách phòng trống hoặc không<br/>khả dụng
    alt Tra phòng hiện tại
    P2->>P3: GET /api/rooms/available hoặc<br/>/api/rooms/unavailable
    P3->>P3: Chốt một thời điểm now theo đồng<br/>hồ server
    P3->>P4: Xét trạng thái phòng và phiên chiếm phòng<br/>tại now
    else Tìm phòng trống theo khoảng yêu cầu
    P2->>P3: GET /api/rooms/available?startTime={t1}&<br/>endTime={t2}
    P3->>P4: Tìm phòng AVAILABLE có thể dùng suốt<br/>khoảng từ t1 đến t2
    else Tìm phòng không khả dụng theo khoảng yêu cầu
    P2->>P3: GET /api/rooms/unavailable?startTime={t1}&<br/>endTime={t2}
    P3->>P4: Tìm phòng bị khóa, bảo trì hoặc có phiên<br/>giao khoảng
    end
    P3-->>P2: 200 • Danh sách phòng đúng tiêu chí, có thể<br/>rỗng
    P2-->>P1: Hiển thị kết quả tại thời điểm hoặc khoảng<br/>đã chọn
```

**Ghi chú thiết kế:**

Route `/api/rooms/available` và `/api/rooms/unavailable`. Gửi cả startTime và endTime hoặc bỏ cả hai; bỏ cả hai thì tra tại giờ server. Thiếu một mốc hoặc t1 ≥ t2 trả 400. Hai phiên dùng nối tiếp đúng mốc kết thúc không bị tính trùng. Chỉ lễ tân và quản lý được tra (policy FrontDesk).

---

<a id="ops-10"></a>
### OPS-10 — Tra nhân viên rảnh hoặc bận theo thời gian

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 28/46

Tra hiện tại xét ca WORKING. Tra theo khoảng xét ca SCHEDULED hoặc WORKING bao phủ cả khoảng và phân công có thời gian giao nhau.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn Rảnh/Bận và chế độ tra cứu
    alt Xem tại thời điểm hiện tại
    P2->>P3: GET /api/staff/available hoặc<br/>/api/staff/unavailable
    P3->>P3: Lấy giờ server tại lúc nhận yêu cầu
    P3->>P4: Xét ca đang làm và phiên chiếm nhân viên tại<br/>thời điểm đó
    else Tra rảnh theo khoảng yêu cầu
    P2->>P3: GET /api/staff/available?startTime={t1}&<br/>endTime={t2}
    P3->>P4: Lọc nhân viên ACTIVE, có ca bao phủ và<br/>không trùng phân công
    else Tra bận theo khoảng yêu cầu
    P2->>P3: GET /api/staff/unavailable?startTime={t1}&<br/>endTime={t2}
    P3->>P4: Tìm phân công đang hiệu lực giao khoảng đã<br/>chọn
    end
    P3-->>P2: 200 • Danh sách nhân viên, có thể rỗng / 400<br/>sai khoảng
    P2-->>P1: Hiển thị nhân viên và điều kiện tra cứu
```

**Ghi chú thiết kế:**

Route `/api/staff/available` và `/api/staff/unavailable` nhận startTime, endTime tùy chọn (gửi cả hai hoặc bỏ cả hai) và trả 200 với danh sách, kể cả rỗng. Bận nghĩa là có phân công xung đột, còn ngoài ca là lý do không đủ điều kiện nhận việc. Thiếu một mốc hoặc khoảng sai trả 400. Chỉ lễ tân và quản lý được tra (policy FrontDesk).

---

<a id="ops-11"></a>
### OPS-11 — Tạo nhóm phiên dịch vụ trong Operation

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 29/46

Khi bàn giao booking đã tiếp nhận, tạo một phiên WAITING cho mỗi dòng dịch vụ còn hiệu lực. Cả nhóm được ghi trong một giao dịch để danh sách tại quầy luôn có đủ phiên cần theo dõi.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Module Booking
    P1->>P2: Bố trí phòng và giờ cho các dòng dịch vụ
    P2->>P3: POST /api/service-sessions (bookingId,<br/>items)
    P3->>P4: Khóa booking qua Booking Contract, kiểm tra CONFIRMED và xác minh tập dòng
    P4-->>P3: Trả DTO booking và tập dòng hợp lệ
    alt Gửi lại đúng nhóm đã tạo
    P3-->>P2: 200 • Các mã phiên đã có
    else Khớp đủ dòng và phòng còn khả dụng
    P3->>P3: Tạo phiên WAITING, lưu hai ID logic<br/>bookingId và bookingDetailId
    P3->>P4: Gọi Booking Contract ghi mốc bàn giao<br/>và cố định tập dòng
    P4-->>P3: Đã ghi trong cùng giao dịch
    P3-->>P2: 201 • Toàn bộ nhóm phiên WAITING
    else Thiếu dòng, sai booking hoặc trùng phòng
    P3-->>P2: 409 • Hủy giao dịch, chưa tạo phiên
    end
    P2-->>P1: Hiển thị nhóm phiên hoặc cho bố trí lại
```

**Ghi chú thiết kế:**

Lệnh nhận bookingId và items gồm bookingDetailId, roomId, expectedStartAt, expectedFinishAt. Booking Contract xác minh đủ dòng và đúng booking. Operation lưu booking_id và booking_details_id làm tham chiếu logic. Tạo nhóm phiên và ghi mốc bàn giao qua Booking Contract trong cùng giao dịch.

---

<a id="ops-12"></a>
### OPS-12 — Điều chỉnh phiên dịch vụ

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 30/46

Đổi phòng hoặc khoảng giờ dự kiến khi phiên còn WAITING. Đổi nhân viên thuộc quy trình điều chỉnh phân công.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn phiên và sửa phòng hoặc giờ
    P2->>P3: PATCH /api/service-sessions/{id}<br/>(roomId, expectedStartAt, expectedFinishAt đã sửa)
    P3->>P4: Đọc phiên, các phân công và lịch giao<br/>khoảng
    alt WAITING và mọi tài nguyên còn khả dụng
    P3->>P4: Lưu phòng và khoảng giờ mới
    P3-->>P2: 200 • Chi tiết phiên sau cập nhật
    else Đã bắt đầu, hết hiệu lực hoặc có xung đột
    P3-->>P2: 409 • Lý do chưa thể lưu
    end
    P2-->>P1: Hiển thị phiên mới hoặc đề nghị bố trí lại
```

**Ghi chú thiết kế:**

Chỉ lễ tân và quản lý được đổi phòng hoặc giờ. Body rỗng hoặc gửi cùng status trả 400 (D-10). Operation kiểm tra lại khả dụng phòng và từng người đã nhận việc khi ghi. Khi có xung đột, toàn bộ phiên giữ cấu hình cũ. Việc đổi phòng hoặc giờ không làm phát sinh phiên thứ hai.

---

<a id="ops-13"></a>
### OPS-13 — Báo sự cố phiên dịch vụ

**Phân loại / API:** Quy trình con / API đã có (D-24, thay cho hủy phiên)  
**Người tham gia:** Lễ tân, quản lý, nhân viên đang được giao phiên  
**Trang PDF gốc:** 31/46

Lịch đã check-in không được hủy dịch vụ. Khi sự cố khiến dịch vụ không thể thực hiện (thú cưng ốm, hoảng loạn, thiết bị hỏng…), người báo ghi lý do; phiên dừng ở INTERRUPTED, dòng booking không tính tiền. Phòng và người thực hiện được giải phóng, phân công vẫn giữ làm lịch sử.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Quầy hoặc nhân viên được giao
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Module Booking
    P1->>P2: Chọn phiên, nhập lý do sự cố
    P2->>P3: POST /api/service-sessions/{id}/incident { reason }
    alt Lý do trống hoặc quá 500 ký tự
    P3-->>P2: 400 • Lý do không hợp lệ
    else Nhân viên không được giao phiên
    P3-->>P2: 403 • Không có quyền
    else Phiên WAITING hoặc IN_PROGRESS
    P3->>P3: Ghi INTERRUPTED, lý do, thời điểm và<br/>người báo
    P3->>P4: Đặt dòng dịch vụ tương ứng thành<br/>INTERRUPTED
    P4-->>P3: Đã cập nhật dòng dịch vụ
    P3-->>P2: 200 • Phiên kèm incident
    else Phiên đã INTERRUPTED
    P3-->>P2: 200 • Giữ lần báo đầu
    else Phiên đã COMPLETED
    P3-->>P2: 409 • Phiên đã hoàn tất
    end
    P2-->>P1: Làm mới danh sách phiên
```

**Ghi chú thiết kế:**

Operation cập nhật phiên và dòng booking qua contract trong cùng giao dịch; Booking từ chối thì cả hai quay lui. Khi đủ tập dòng bàn giao và mọi phiên đã kết thúc, OPS-22 mở BOOK-06. Lịch có dịch vụ hoàn thành tiếp tục BILL-01; lịch mà mọi dòng INTERRUPTED vẫn chốt COMPLETED nhưng không lập hóa đơn và rời hàng chờ.

---


## Phân công và thực hiện dịch vụ

<a id="ops-14"></a>
### OPS-14 — Phân công và tự gửi thông báo lần đầu

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý phân công nhân viên  
**Trang PDF gốc:** 32/46

Khi ghi phân công thành công, server tự gọi nghiệp vụ thông báo đúng một lần cho nhân viên nhận việc. WPF chỉ gửi lệnh phân công.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Thông báo nội bộ
    P1->>P2: Chọn phiên WAITING và nhân viên đủ điều<br/>kiện
    P2->>P3: POST /api/service-sessions/{id}/assignments<br/>(staffId)
    P3->>P3: Kiểm tra ca, xung đột và quyền phân<br/>công
    alt Phân công mới
    P3->>P3: Tạo assignment cho nhân viên
    P3->>P4: Tạo thông báo giao việc cho assignment mới
    P4-->>P3: Thông báo chưa đọc đã ghi
    P3-->>P2: 201 • Phân công đã lưu và đã tạo thông báo
    else Gửi lại cùng yêu cầu đã thành công
    P3-->>P2: 200 • Phân công đã có
    else Nhân viên bận hoặc phiên không cho phân công
    P3-->>P2: 409 • Không ghi phân công
    end
    P2-->>P1: Hiển thị người nhận hoặc lý do xung đột
```

**Ghi chú thiết kế:**

Ghi phân công và thông báo in-app trong cùng giao dịch, với khóa duy nhất theo sự kiện giao việc. Dùng lại cùng nghiệp vụ thông báo khi nhắc thủ công ở OPS-17. Mỗi lần đổi người là một sự kiện giao việc mới.

---

<a id="ops-15"></a>
### OPS-15 — Điều chỉnh phân công

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 33/46

Quầy đổi người phụ trách khi phiên còn WAITING. Người mới cần thuộc ca phù hợp và rảnh trong toàn bộ khoảng dự kiến.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Thông báo nội bộ
    P1->>P2: Chọn phân công và nhân viên thay thế
    P2->>P3: PATCH /api/service-sessions/{id}/assignments/<br/>{assignmentId} (staffId)
    P3->>P3: Kiểm tra phiên, liên kết assignment,<br/>ca và xung đột
    alt Người mới hợp lệ và khác người cũ
    P3->>P3: Cập nhật phân công, ghi lịch sử đổi<br/>người
    P3->>P4: Ghi thông báo giao việc một lần cho người<br/>mới
    P4-->>P3: Đã ghi cho đúng người nhận
    P3-->>P2: 200 • Phân công đã đổi
    else Cùng người đang phụ trách
    P3-->>P2: 200 • Phân công hiện tại
    else Không đủ điều kiện
    P3-->>P2: 409 • Giữ nguyên phân công cũ
    end
    P2-->>P1: Hiển thị người đang phụ trách
```

**Ghi chú thiết kế:**

Lưu lịch sử đổi người, thu hồi quyền thao tác của người cũ và cập nhật danh sách việc. Chỉ tạo thông báo giao việc cho người mới khi người nhận thay đổi thực sự.

---

<a id="ops-16"></a>
### OPS-16 — Hủy phân công

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 34/46

Rút một nhân viên khỏi phiên còn WAITING. Nếu phiên hết người phụ trách, cần phân công lại trước khi bắt đầu.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn người cần rút và xác nhận
    P2->>P3: DELETE /api/service-sessions/{id}/assignments/<br/>{assignmentId}
    P3->>P4: Kiểm tra phân công thuộc phiên và trạng thái<br/>hiện tại
    alt WAITING và phân công đang hiệu lực
    P3->>P4: Hủy phân công và giải phóng nhân viên
    P3-->>P2: 204 • Đã hủy
    else Phân công đã hủy
    P3-->>P2: 204 • Đã xử lý
    else Phiên đã bắt đầu hoặc kết thúc
    P3-->>P2: 409 • Phiên đã khóa phân công
    end
    P2-->>P1: Hiển thị danh sách nhân viên còn được giao
```

**Ghi chú thiết kế:**

Operation vô hiệu hóa phân công và liên kết công việc của người cũ, lưu lịch sử ai đã từng được giao. Nhân viên mở thông báo cũ sẽ được kiểm tra lại quyền theo phân công hiện tại.

---

<a id="ops-17"></a>
### OPS-17 — Nhắc việc và nhận thông báo tự động

**Phân loại / API:** Quy trình con / API đã có  
**Người tham gia:** Nhân sự có quyền trên phiên gửi nhắc. Nhân viên được giao nhận thông báo.  
**Trang PDF gốc:** 35/46

Lễ tân, quản lý hoặc nhân viên được ủy quyền trên phiên có thể gửi nhắc nhiều lần. Người nhận do server xác định từ phân công còn hiệu lực.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Người gửi nhắc
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as WPF nhân viên
    participant P5 as Nhân viên
    opt Người có quyền chủ động nhắc việc
    P1->>P2: Chọn phân công và nhấn Gửi<br/>nhắc
    P2->>P3: POST /api/service-sessions/{id}/notifications<br/>(assignmentId) + Idempotency-Key
    P3->>P3: Kiểm tra quyền, phiên WAITING và<br/>khóa gửi lại
    P3-->>P2: 201 • Thông báo nhắc mới / 200 đã ghi cùng khóa / 403 sai quyền
    P2-->>P1: Hiển thị kết quả gửi
    end
    par Nhận thông báo nền
    loop Ngay sau đăng nhập và mỗi 30 giây khi còn phiên WPF
    P4->>P3: GET /api/me/notifications<br/>+ If-None-Match: {ETag}
    P3-->>P4: 200 • Thông báo của staff_id trong JWT và<br/>ETag / 304 nếu không đổi
    P4-->>P5: Cập nhật số chưa đọc và các<br/>thông báo mới
    end
    and Xử lý thao tác trên màn hình
    opt Người nhận mở một thông báo đã tải
    P5->>P4: Chọn công việc
    P4->>P3: GET /api/service-sessions/{id}
    P3-->>P4: 200 • Chi tiết phiên / 403 nếu đã<br/>thu hồi phân công
    P4->>P3: PATCH /api/me/notifications/{id}<br/>{"isRead":true}
    P3-->>P4: 204 • Đã đánh dấu đã đọc
    end
    end
```

**Ghi chú thiết kế:**

GET chỉ đọc, POST tạo một lần nhắc mới cho mỗi thao tác có chủ ý. WPF sinh Idempotency-Key mới cho mỗi lần nhấn và dùng lại đúng khóa, đúng nội dung khi thử lại; cùng khóa khác nội dung trả 409. Thăm dò mặc định mỗi 30 giây, gửi lại ETag trong If-None-Match để nhận 304 khi không đổi, dừng khi đăng xuất và bỏ qua nhịp nếu request trước chưa xong. Đánh dấu đã đọc dùng PATCH với isRead (D-10).

---

<a id="ops-18"></a>
### OPS-18 — Bắt đầu dịch vụ được giao

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Nhân viên được phân công  
**Trang PDF gốc:** 36/46

Nhân viên mở công việc và bắt đầu khi phiên đang WAITING, đã có phòng và đúng phân công.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân viên
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Module Booking
    participant P5 as PostgreSQL
    P1->>P2: Mở công việc và nhấn Bắt đầu
    P2->>P3: PATCH /api/service-sessions/{id}<br/>{"status":"IN_PROGRESS"}
    P3->>P5: Đọc phiên, phòng, phân công và người thao tác
    alt Được giao, có phòng, đang WAITING
    P3->>P5: Chuyển IN_PROGRESS và đặt startedAt
    P3->>P4: Chuyển dòng dịch vụ sang WORKING trong cùng giao dịch
    P4-->>P3: Đã đồng bộ dòng dịch vụ
    P3-->>P2: 200 • Phiên đang thực hiện và<br/>giờ bắt đầu
    P2-->>P1: Chuyển công việc sang Đang<br/>thực hiện
    else Gửi lại cùng lệnh
    P3-->>P2: 200 • Trạng thái và startedAt đã<br/>lưu
    P2-->>P1: Hiển thị thời gian bắt đầu cũ
    else Sai phân công hoặc điều kiện bắt đầu
    P3-->>P2: 403 sai người / 409 sai trạng thái<br/>hoặc thiếu phòng
    P2-->>P1: Hiển thị lý do, tải lại phiên
    end
```

**Ghi chú thiết kế:**

Route mở cho mọi tài khoản nhân sự (StaffOnly); service yêu cầu người gọi có phân công còn hiệu lực trên phiên. staff_id đến từ JWT. Server đặt startedAt một lần. Nếu gửi lại cùng lệnh đã thành công, WPF nhận trạng thái hiện tại và giờ bắt đầu đã ghi. Không gửi status cùng phòng/giờ trong một request (400).

---

<a id="ops-19"></a>
### OPS-19 — Lễ tân cập nhật ghi chú chăm sóc

**Phân loại / API:** Mở rộng / API đã có  
**Người tham gia:** Lễ tân ghi nhận yêu cầu của khách hoặc nhân viên chăm sóc  
**Trang PDF gốc:** 37/46

Khách và nhân viên phòng báo nội dung cho lễ tân. Lễ tân kiểm tra đúng thú cưng trước khi cập nhật specialNote.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Lễ tân
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Module Customer
    P1->>P2: Chọn thú cưng và kiểm tra nội dung cần ghi
    P2->>P3: PATCH /api/pets/{id}<br/>{"specialNote":"..."}
    P3->>P3: Xác thực JWT và quyền receptionist
    alt Đúng lễ tân và được truy cập hồ sơ
    P3->>P4: Khóa hồ sơ thú cưng, kiểm tra ACTIVE và độ dài
    P4->>P4: Lưu specialNote (null để xóa)
    P4-->>P3: Kết quả cập nhật
    P3-->>P2: 200 • Hồ sơ có ghi chú mới / 404 thiếu pet /<br/>400 pet ngừng hoạt động
    P2-->>P1: Hiển thị ghi chú vừa lưu
    else Tài khoản khách hoặc vai trò khác
    P3-->>P2: 403 • Chỉ lễ tân được sửa ghi chú chăm sóc
    P2-->>P1: Hiển thị hướng dẫn liên hệ lễ tân
    end
```

**Ghi chú thiết kế:**

Customer sở hữu specialNote. Route riêng `PUT /api/pets/{id}/special-note` đã gộp vào `PATCH /api/pets/{id}` (D-10). Endpoint kiểm tra role receptionist ở mọi đường ghi, gồm PATCH thú cưng và body tạo thú cưng (CUS-04). Yêu cầu của người không có quyền bị từ chối trước khi ghi bất kỳ trường nào; quản lý vẫn sửa được các trường khác (D-06).

---

<a id="ops-20"></a>
### OPS-20 — Hoàn tất phiên dịch vụ

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Nhân viên được phân công  
**Trang PDF gốc:** 38/46

Nhân viên xác nhận xong phần việc của mình. Lễ tân nhìn thấy thay đổi ở lần làm mới màn hình phiên dịch vụ kế tiếp.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân viên
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Module Booking
    P1->>P2: Nhấn Hoàn thành trên công việc được giao
    P2->>P3: PATCH /api/service-sessions/{id}<br/>{"status":"COMPLETED"}
    alt Đúng phân công và phiên IN_PROGRESS
    P3->>P3: Lưu phiên COMPLETED và finishedAt
    P3->>P4: Đặt riêng dòng dịch vụ tương ứng thành<br/>COMPLETED
    P4-->>P3: Kết quả cập nhật dòng dịch vụ
    P3-->>P2: 200 • Phiên đã hoàn thành
    else Lặp lại đúng thao tác đã thành công
    P3-->>P2: 200 • Kết quả và thời điểm đã ghi
    else Sai người hoặc sai trạng thái
    P3-->>P2: 403 sai phân công / 409 sai trạng thái
    end
    P2-->>P1: Hiển thị kết quả công việc
```

**Ghi chú thiết kế:**

Operation ghi finishedAt một lần và cập nhật dòng booking tương ứng qua contract trong cùng giao dịch. Booking cha tiếp tục CONFIRMED đến khi lễ tân bấm nút chốt. Nếu ghi dòng dịch vụ thất bại, hoàn tác giao dịch để client có thể gửi lại.

---

<a id="ops-21"></a>
### OPS-21 — Nhân viên đăng nhập và nhận danh sách việc

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Nhân viên thực hiện dịch vụ  
**Trang PDF gốc:** 39/46

Nhân viên dùng cùng API với quầy. WPF lấy role trả về để mở màn hình công việc và chỉ tải phiên, thông báo của tài khoản đang đăng nhập.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân viên
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Nhập số điện thoại, mật khẩu và nhấn Đăng<br/>nhập
    P2->>P3: POST /api/auth/login (phone,<br/>password)
    P3->>P4: Tìm hồ sơ nhân viên ACTIVE
    P4-->>P3: Role và hash mật khẩu
    alt Mật khẩu đúng, ghi nhận đăng nhập thành công
    P3->>P4: Ghi last_login_at, nâng cấp hash nếu cần
    P4-->>P3: Đã cập nhật
    P3-->>P2: 200 • accessToken, expiresAtUtc, role, user
    par Tải công việc bằng Bearer
    P2->>P3: GET /api/me/service-sessions
    P3-->>P2: 200 • Các phiên được giao
    P2-->>P1: Hiển thị các phiên được giao
    and Khởi động theo dõi thông báo bằng Bearer
    loop Ngay khi đăng nhập và mỗi 30 giây đến lúc đăng xuất
    P2->>P3: GET /api/me/notifications
    P3-->>P2: 200 • Thông báo của nhân viên
    P2-->>P1: Cập nhật thông báo chưa đọc
    end
    end
    else Yêu cầu sai hoặc xác thực thất bại
    P3-->>P2: 400 biểu mẫu sai / 401 đăng nhập thất bại
    P2-->>P1: Giữ màn hình đăng nhập
    end
```

**Ghi chú thiết kế:**

Dùng chung `POST /api/auth/login` (D-02). Các API /api/me/... suy ra người nhận từ staff_id trong JWT; nhân viên cũng xem ca của mình qua `GET /api/me/staff-shifts`. Vòng thông báo là cùng vòng thăm dò của OPS-17, có ETag/304. Lỗi tải công việc được xử lý ở màn hình công việc, độc lập với kết quả xác thực.

---

<a id="ops-22"></a>
### OPS-22 — Theo dõi phiên dịch vụ, gom theo booking

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 40/46

Màn hình lấy các phiên hiện tại từ Operation và hiển thị theo bookingId, gồm cả các phiên đã hoàn thành hoặc hủy thuộc cùng nhóm.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở màn hình Phiên dịch vụ tại quầy
    loop Tải ngay và mỗi 15 giây khi màn hình còn mở
    P2->>P3: GET /api/service-sessions/current?<br/>afterBookingId=&pageSize= + If-None-Match
    P3->>P4: Lấy nhóm hiện tại và mọi phiên trong từng<br/>nhóm
    P4-->>P3: booking_id, phiên, trạng thái, phòng và<br/>người thực hiện
    P3->>P3: Đếm phiên theo trạng thái, tính cờ<br/>canCompleteBooking, canCreateInvoice
    alt Dữ liệu không đổi so với ETag đã gửi
    P3-->>P2: 304 • Không có body
    P2-->>P1: Giữ nguyên màn hình
    else Có thay đổi
    P3-->>P2: 200 • items nhóm, cờ thao tác, nextAfterBookingId<br/>và ETag mới
    alt canCompleteBooking hoặc canCreateInvoice
    P2-->>P1: Mở thao tác chốt (BOOK-06) hoặc lập hóa đơn<br/>(BILL-01)
    else Còn phiên đang chờ, đang làm hoặc thiếu phiên bàn giao
    P2-->>P1: Hiển thị các phiên còn việc và khóa nút
    end
    end
    end
```

**Ghi chú thiết kế:**

Hai cờ canCompleteBooking, canCreateInvoice do server tính; WPF dùng trực tiếp để mở hoặc khóa nút, không tự suy ra từ trạng thái phiên. Route trả ETag; WPF gửi lại trong If-None-Match để nhận 304 khi không đổi. Quầy lấy cả nhóm chuyển ca/ngày và phân trang theo bookingId (afterBookingId, nextAfterBookingId) trước khi tải phiên. Đối chiếu đủ tập dòng đã bàn giao. Booking CONFIRMED đủ điều kiện mở BOOK-06 rồi BILL-01. Booking đã COMPLETED nhưng chưa có hóa đơn chỉ mở BILL-01. Tra hóa đơn hiệu lực qua contract Billing để đưa nhóm đã lập hóa đơn ra khỏi hàng chờ. Nhóm mà mọi phiên INTERRUPTED vẫn mở BOOK-06 và rời hàng chờ sau khi chốt vì không có gì để lập hóa đơn (D-24). Chỉ báo một lần cho mỗi nhóm sẵn sàng.

---


## Hóa đơn và thanh toán

<a id="bill-01"></a>
### BILL-01 — Tạo hóa đơn

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 41/46

Billing lập hóa đơn cho các dòng dịch vụ đã hoàn thành, theo giá đã lưu trên booking. Mỗi booking có tối đa một hóa đơn hiệu lực.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Module Booking
    participant P5 as Module Resource
    participant P6 as PostgreSQL
    P1->>P2: Lập hóa đơn cho booking<br/>đã chốt
    P2->>P3: POST /api/invoices<br/>(bookingId)
    P3->>P6: Tìm hóa đơn hiệu lực theo bookingId
    alt Đã có hóa đơn hiệu lực
    P3-->>P2: 200 • Trả hóa đơn hiện có
    else Chưa có hóa đơn
    P3->>P4: Lấy trạng thái và các dòng COMPLETED cùng đơn giá<br/>đã chốt
    P4-->>P3: Dữ liệu lập hóa đơn
    alt Booking COMPLETED và có dòng đủ điều kiện
    P3->>P5: Tra mô tả dịch vụ cho từng dòng
    P5-->>P3: Mô tả cho snapshot
    P3->>P6: Lưu hóa đơn UNPAID và các dòng trong một giao dịch
    P3-->>P2: 201 hóa đơn mới hoặc 200 nếu quầy khác đã tạo
    else Chưa chốt hoặc thiếu dữ liệu tính tiền
    P3-->>P2: 409 • Chưa thể lập hóa<br/>đơn / 404 không có booking
    end
    end
    P2-->>P1: Mở hóa đơn hoặc hiển thị<br/>lý do
```

**Ghi chú thiết kế:**

Gọi cùng BOOK-06. Khi chốt nhóm, quầy gọi PATCH completed thành công rồi mới POST hóa đơn. Nếu POST lỗi, booking vẫn COMPLETED và có thể thử lại BILL-01. Loại dòng CANCELLED khỏi tiền dịch vụ. Khóa duy nhất theo bookingId cho hóa đơn còn hiệu lực bảo vệ cả khi hai quầy cùng bấm.

---

<a id="bill-02"></a>
### BILL-02 — Áp dụng giảm giá

**Phân loại / API:** Mở rộng / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 42/46

Lễ tân hoặc quản lý áp dụng số tiền giảm trên hóa đơn UNPAID trước lúc thu tiền. Mức giảm mặc định bằng 0.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Lễ tân / quản lý
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Mở hóa đơn và nhập số tiền giảm
    P2->>P3: PATCH /api/invoices/{id}<br/>{"discountAmount":...}
    P3->>P3: Kiểm tra quyền lễ tân hoặc quản lý
    P3->>P4: Đọc trạng thái và subtotal hiện tại
    alt UNPAID và mức giảm từ 0 đến subtotal
    P3->>P4: Ghi mức giảm và tính lại totalAmount
    P3-->>P2: 200 • Tạm tính, giảm giá và tổng phải thu
    P2-->>P1: Hiển thị số tiền mới trước khi thanh toán
    else Sai quyền, số tiền hoặc trạng thái
    P3-->>P2: 403 sai quyền / 422 mức giảm sai / 409 hóa<br/>đơn đã đóng
    P2-->>P1: Hiển thị lý do, giữ tổng tiền hiện có
    end
```

**Ghi chú thiết kế:**

Route riêng `PUT /api/invoices/{id}/discount` đã gộp vào `PATCH /api/invoices/{id}` (D-10), dành cho lễ tân và quản lý (policy FrontDesk, D-21). Server tính totalAmount = subtotal - discountAmount. Chọn giảm theo số tiền, đúng trường DiscountAmount của model. Đặt lại cùng mức giảm không làm giảm thêm lần nữa.

---

<a id="bill-03"></a>
### BILL-03 — Ghi nhận thanh toán

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 43/46

Quầy ghi nhận toàn bộ số tiền đã nhận bằng tiền mặt hoặc chuyển khoản. Billing gọi contract Booking với mã booking lấy từ hóa đơn. Máy chủ trả biên nhận sau khi cả hai module đã ghi thành công.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as Module Booking
    participant P5 as PostgreSQL
    P1->>P2: Mở hóa đơn cần thu
    P2->>P3: GET /api/invoices/{id}
    P3-->>P2: 200 • Hóa đơn và tổng phải thu
    P1->>P2: Chọn phương thức, nhập số tiền<br/>và xác nhận đã nhận
    P2->>P3: POST /api/invoices/{id}/payments +<br/>Idempotency-Key
    P3->>P5: Billing mở giao dịch, khóa hóa đơn và tra khóa chống lặp
    alt Cùng khóa và nội dung với giao dịch đã commit
    P3-->>P2: 200 • Biên nhận đã ghi
    else Hóa đơn UNPAID, khoản thu mới bằng tổng phải thu
    P3->>P5: Ghi Payment SUCCESS, paidAt và Invoice PAID
    P3->>P4: IBookingModule.MarkPaidAsync(bookingId)
    P4->>P5: Chuyển COMPLETED sang PAID<br/>trong cùng giao dịch
    alt Booking đã ghi PAID cho đúng lần thu
    P4-->>P3: Đã cập nhật booking
    P3->>P5: Commit giao dịch
    P3-->>P2: 201 • Biên nhận, hóa đơn và<br/>booking PAID
    else Booking từ chối hoặc gặp lỗi lưu dữ liệu
    P3->>P5: Rollback cả lần ghi nhận
    P3-->>P2: 409 sai trạng thái / 503 lỗi tạm<br/>thời
    end
    else Sai số tiền, xung đột khóa hoặc hóa đơn đã đóng
    P3-->>P2: 422 sai số tiền / 409 xung đột
    end
    P2-->>P1: Hiển thị biên nhận hoặc kết quả<br/>để đối soát
```

**Ghi chú thiết kế:**

Quầy gửi amount, paymentMethod và transactionReference nếu có. Billing truyền invoice.bookingId vào contract nội bộ `IBookingModule.MarkPaidAsync`; API PATCH booking của quầy không nhận status paid. Nếu mất phản hồi hoặc gặp lỗi tạm thời, đối soát rồi gửi lại cùng Idempotency-Key và nội dung để lấy biên nhận. Lần gửi lại chỉ ghi nhận số tiền đã nhận.

---

<a id="bill-04"></a>
### BILL-04 — Tìm và xem hóa đơn

**Phân loại / API:** Bắt buộc / API đã có  
**Người tham gia:** Lễ tân, quản lý  
**Trang PDF gốc:** 44/46

Tìm theo mã booking, trạng thái hoặc thời gian. Chi tiết cho biết dịch vụ đã tính tiền, mức giảm và các khoản đã thu.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as Client WPF
    participant P3 as Server PetSpa
    participant P4 as PostgreSQL
    P1->>P2: Chọn tiêu chí rồi nhấn Tìm hóa đơn
    P2->>P3: GET /api/invoices?bookingId={id}&<br/>status={status}&from={t1}&to={t2}
    P3->>P4: Tìm hóa đơn theo bộ lọc và phân trang
    P3-->>P2: 200 • items và nextCursor / 400 bộ lọc sai
    alt Có hóa đơn
    P2-->>P1: Hiển thị danh sách
    P1->>P2: Chọn một hóa đơn
    P2->>P3: GET /api/invoices/{id}
    P3->>P4: Đọc invoice, invoice_item và payment
    P3-->>P2: 200 • Dòng tiền và thanh toán / 404 nếu<br/>không còn hồ sơ
    P2-->>P1: Hiển thị chi tiết, cho phép in khi tải thành<br/>công
    else Danh sách rỗng
    P2-->>P1: Hiển thị chưa tìm thấy và giữ bộ lọc
    end
```

**Ghi chú thiết kế:**

WPF dùng dữ liệu snapshot từ hóa đơn để hiển thị và in. API danh sách sắp theo mã hóa đơn giảm dần, from/to lọc theo thời điểm tạo, trả kết quả phân trang (nextCursor là số) gồm mã hóa đơn, mã booking, tổng tiền và trạng thái.

---


## Toàn hệ thống

<a id="e2e-01"></a>
### E2E-01 — Từ tiếp nhận đến chốt nhóm phiên và thu tiền

**Phân loại / API:** Tổng hợp / API đã có  
**Người tham gia:** Lễ tân, quản lý và nhân viên thực hiện dịch vụ  
**Trang PDF gốc:** 45/46

Lễ tân tiếp nhận, bố trí phiên và chốt nhóm. Nhân viên phòng nhận việc, bắt đầu và kết thúc phiên được giao.

**Sơ đồ trình tự (Mermaid, có thể chỉnh sửa):**

```mermaid
sequenceDiagram
    autonumber
    participant P1 as Nhân sự tại quầy
    participant P2 as WPF tại quầy
    participant P3 as Server PetSpa
    participant P4 as Module Booking
    participant P5 as WPF nhân viên
    participant P6 as Nhân viên
    P1->>P2: Tạo booking cho khách và<br/>thú cưng
    P2->>P3: POST /api/bookings
    P3-->>P2: 201 • Booking PENDING
    P1->>P2: Khi khách đến, xác nhận<br/>tiếp nhận
    P2->>P3: PATCH /api/bookings/{id}<br/>với body {"status":"confirmed"}
    P3-->>P2: 200 • Booking<br/>CONFIRMED
    P1->>P2: Bố trí phiên rồi phân công<br/>nhân viên
    P2->>P3: Tạo nhóm phiên và phân<br/>công (OPS-11, OPS-14)
    P3-->>P2: Nhóm WAITING và thông<br/>báo giao việc
    P6->>P5: Mở công việc, bắt đầu rồi<br/>hoàn tất phiên
    P5->>P3: PATCH /api/service-sessions/{id} với status<br/>IN_PROGRESS rồi COMPLETED (OPS-18, OPS-20)
    P3-->>P5: Phiên COMPLETED
    loop Màn hình quầy mở, mỗi 15 giây
    P2->>P3: GET /api/service-sessions/<br/>current
    P3-->>P2: Các nhóm phiên theo<br/>bookingId
    end
    P2-->>P1: Báo nhóm đã xong và bật<br/>nút Chốt và tạo hóa đơn
    P1->>P2: Chốt trạng thái completed<br/>và tạo hóa đơn
    P2->>P3: PATCH /api/bookings/{id}<br/>với body {"status":"completed"}
    P3-->>P2: 200 • Booking<br/>COMPLETED
    P2->>P3: POST /api/invoices (bookingId của nhóm đã<br/>chốt)
    P3-->>P2: 201 hóa đơn mới / 200<br/>hóa đơn đã có
    P2-->>P1: Hiển thị hóa đơn và số<br/>tiền cần thu
    P1->>P2: Xác nhận đã nhận tiền
    P2->>P3: POST /api/invoices/{id}/<br/>payments + Idempotency-Key
    P3->>P4: Billing gọi contract<br/>MarkPaidAsync(bookingId)
    P4-->>P3: Booking PAID
    P3-->>P2: 201 • Đã commit, trả biên<br/>nhận và trạng thái PAID
```

**Ghi chú thiết kế:**

Màn hình quầy lấy phiên từ Operation theo bookingId. Khi mọi phiên kết thúc và có ít nhất một dịch vụ hoàn thành, WPF báo cho lễ tân và chờ thao tác chủ động. Khi nhóm phiên hoàn tất, quầy gọi BOOK-06 để chốt COMPLETED rồi BILL-01 để tạo hóa đơn; đây là hai quy trình riêng được gọi nối tiếp. Sau khi có hóa đơn, thu tiền theo BILL-03; nếu thanh toán thành công thì Billing tiếp tục gọi contract sang Booking để cập nhật trạng thái PAID.

---


## Nguồn đối chiếu (trang 46)

- **UseCase_v4.md, 03_Quy_tac_nghiep_vu_v4.md, 02_ERD_v4.md:** bản 4.0 thay cho UseCase.docx và hai tệp .docx ERD/Quy tắc nghiệp vụ (bản 3.0 vẫn giữ để tham khảo).
- **UseCase.docx:** danh mục, actor, đặc tả, BR01–BR14 và kịch bản demo (bản 3.0).
- **docs/decisions.md:** các điểm cố ý lệch thiết kế gốc (D-01 đến D-10), gồm kho tài khoản riêng, đăng nhập chung, mã kích hoạt, đăng xuất thu hồi token, phân quyền admin, phân trang cursor và chuẩn hóa PATCH.
- **openapi.yaml và docs/wpf-client-contract.md:** route, body, mã phản hồi, ETag/304, Idempotency-Key và luồng nút trên màn hình quầy.
- **AuthEndpoints.cs, LoginService.cs, AuthorizationPolicies.cs:** route đăng nhập, kết quả đăng nhập, role và policy.
- **Customer, Resource, BookingService.cs, OperationModule.cs và Billing:** đối chiếu endpoint, điều kiện và trạng thái hiện hành.
- **Enum BookingStatus và cấu hình Booking:** đã có PENDING, CONFIRMED, COMPLETED, PAID, CANCELLED; ràng buộc ck_booking_status và ck_booking_handoff chặn trạng thái và mốc bàn giao sai. StaffShiftStatus đã có WORKING.

---

*Tài liệu trích xuất: 43 sơ đồ từ 46 trang PDF, đối chiếu lại với mã nguồn ngày 09/12/2026. Khi mã nguồn và tài liệu này khác nhau, `openapi.yaml` là nguồn chuẩn; ghi điểm lệch mới vào `docs/decisions.md`.*
