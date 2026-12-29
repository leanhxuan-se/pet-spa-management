# Báo cáo kiểm tra trước khi deploy

Ngày 30/12/2026, nhánh `fix/pre-deploy`. Đích deploy: Azure App Service (API) và Supabase (PostgreSQL).

## Kết luận

**Chưa deploy ngay được.** Code, tài liệu và cấu trúc database đã đạt. Còn ba việc phải làm ngoài code:

1. **Đổi hoặc khóa các tài khoản mẫu trên Supabase.** Cả 6 tài khoản ở đó, gồm admin duy nhất, đều dùng mật khẩu công khai trong [seed-test-data.sql](../tests/sql/seed-test-data.sql). Xem [bước 2](#2-xử-lý-tài-khoản-mẫu).
2. **Đưa nhánh `fix/pre-deploy` vào `dev` rồi `main`, CI xanh.** `main` đang chậm hơn `dev` 158 commit. Nhánh này merge vào `dev` không xung đột, nhưng chưa chạy CI lần nào.
3. **Đặt App settings trên Azure**, đặc biệt là `ASPNETCORE_FORWARDEDHEADERS_ENABLED` và khóa JWT mới. Xem [README](../README.md#cấu-hình-trên-azure-app-service).

## Lỗi đã sửa

| Mức | Lỗi | Cách sửa |
|---|---|---|
| Chặn | Hai yêu cầu thu tiền cùng lúc ghi hai khoản thu. Giảm giá, bàn giao, hủy lịch, xếp ca, phân công, xếp phòng và khóa admin cuối cùng cũng gặp lỗi tương tự khi hai yêu cầu chồng nhau. | Khóa hàng trước khi kiểm tra ([D-28](decisions.md)). 14 test song song đều thất bại trước khi sửa và đạt sau khi sửa. |
| Cao | Sau proxy của Azure, mọi người dùng chung hạn mức 30 lần đăng nhập mỗi phút. | Bật forwarded headers bằng App setting; có test cho hai IP khác nhau. |
| Cao | Log ở Production ghi cả query string, nên lộ số điện thoại khi tìm khách. | Tắt dòng log đó trong code. |
| Vừa | `/health/ready` vẫn trả 200 ngay sau khi PostgreSQL dừng. | Chạy `SELECT 1` thay vì chỉ mở kết nối. |
| Vừa | Ký tự NUL trong văn bản gây lỗi 500. | Trả 400. |
| Vừa | Lỗi 401, 403, 429 từ middleware thiếu `detail` mà client WPF cần. | Bổ sung thông điệp tiếng Việt. |
| Vừa | `openapi.yaml` khác code ở `/health/ready` và một số mã lỗi. | Sửa hợp đồng; test so toàn bộ 78 thao tác với code. |
| Vừa | CI không quét lỗ hổng gói, không phát hiện migration thiếu, không build Docker. | Thêm ba job chạy song song. |
| Vừa | README, `README.Docker.md`, `decisions.md` và bốn tệp thiết kế v4 lệch với code (cổng, D-25, D-27, cột, migration). | Cập nhật. |
| Nhỏ | Code lệch coding convention: namespace, tên, `internal`, `Result<T>`, service gọi thẳng `DbContext`, `using` và mã thừa. | Sửa hết; test kiến trúc không còn danh sách ngoại lệ. Tên trong database giữ nguyên. |

## Kết quả kiểm tra

| Phần | Kết quả |
|---|---|
| Build và test trên bản clone sạch | 248/248 test đạt, 0 bị bỏ qua, 0 warning |
| Độ bao phủ (đo trước khi sửa) | 91% số dòng, không tính migration |
| Gói NuGet | 11 project, không có lỗ hổng đã biết |
| Model EF và migration | Sáu `DbContext` không thiếu migration |
| Migration trên database trống | Chạy sạch; cấu trúc giống script trong [database.md](database.md) |
| Migration trên bản sao lưu 26/12 | Không mất dòng, tổng tiền không đổi |
| Supabase (chỉ đọc) | Đủ 24 migration; không có dữ liệu mồ côi, hóa đơn sai tổng hay lịch trùng; `anon` và `authenticated` không có quyền trên các bảng |
| Gói publish ở chế độ Production | Không chứa `appsettings*.json`; thiếu cấu hình thì dừng ngay; Swagger tắt; CORS chặn nguồn lạ |
| Luồng E2E-01 với năm vai trò | 124/125 lời gọi đúng mong đợi (xem dòng đầu mục dưới) |
| Tải nhẹ với 20.000 lịch cũ, 12 kết nối | 15 client: khoảng 220 yêu cầu/giây, p95 94 ms (thông báo) và 181 ms (hàng chờ). 60 client: p95 456 ms, không lỗi |

## Để nguyên hoặc chưa kiểm chứng

- Gửi sai `Content-Type` khi chưa đăng nhập nhận 401 thay vì 415. Không ảnh hưởng client đúng hợp đồng.
- **Docker:** máy kiểm tra không chạy được Docker Desktop. Job `docker` trong CI sẽ là lần build đầu tiên.
- **Gemini:** chưa gọi thật vì chưa có khóa. Test chỉ dùng phản hồi giả lập. Không có khóa thì chỉ tính năng gợi ý trả 503.
- **Azure thật:** forwarded headers và nơi lưu khóa Data Protection mới được kiểm tra trên máy và đối chiếu tài liệu Microsoft.
- **Chứng chỉ database:** chuỗi kết nối đang dùng `Trust Server Certificate=true`, tức mã hóa nhưng không xác minh máy chủ. `SSL Mode=VerifyFull` kèm chứng chỉ CA của Supabase an toàn hơn.
- **Tệp cần xuất lại từ bản `.md`:** `02_ERD_v4.docx`, `03_Quy_tac_nghiep_vu_v4.docx`, `UseCase_v4.docx`, `Diagram_v4.pdf` trong `docs/Base/`.

## Quy trình deploy

### 1. Sao lưu database

```powershell
pg_dump --format=custom --no-owner --no-privileges --schema=petspa_auth --schema=billing --schema=booking --schema=customer --schema=operation --schema=resource --file=backup/supabase-truoc-deploy.dump --dbname="<host, port, user, dbname của session pooler>"
```

Dùng `pg_dump` bản 17 trở lên.

### 2. Xử lý tài khoản mẫu

Dữ liệu trên Supabase hiện toàn là dữ liệu mẫu. Nếu cần chạy thật với dữ liệu sạch, tạo database mới, áp dụng migration rồi [tạo admin đầu tiên](../README.md#tài-khoản-quản-trị-ban-đầu). Nếu giữ dữ liệu này, làm ba bước sau; các bước đã được thử trên bản sao cục bộ.

1. Khóa mọi tài khoản mẫu trừ admin. Kết quả mong đợi là `UPDATE 5`.

   ```sql
   BEGIN;
   UPDATE petspa_auth.accounts
   SET is_enabled = false, token_version = token_version + 1, updated_at = now()
   WHERE login_phone LIKE '0900990%' AND login_phone <> '0900990101';
   COMMIT;
   ```

2. Chạy API trên máy với chuỗi kết nối Supabase, mở `http://localhost:5052/swagger`, đăng nhập bằng admin mẫu rồi gọi lần lượt:
   - `PATCH /api/me/profile` với `fullName`, `email` và `phone` thật. Số điện thoại mới là số đăng nhập mới.
   - `POST /api/auth/change-password` với `currentPassword` và `newPassword`.
3. Kiểm tra: câu lệnh sau phải trả `0`. Sau đó admin tạo hồ sơ và tài khoản cho nhân viên thật qua API.

   ```sql
   SELECT count(*) FROM petspa_auth.accounts WHERE is_enabled AND login_phone LIKE '0900990%';
   ```

### 3. Đưa code lên

1. Mở PR `fix/pre-deploy` → `dev`, chờ CI xanh, rồi `dev` → `main`.
2. Đặt App settings theo [README](../README.md#cấu-hình-trên-azure-app-service), bật HTTPS Only, đặt Health check là `/health/ready`.
3. Bản này không có migration mới và Supabase đã đủ 24 migration, nên không cần chạy migration.
4. Tạo gói rồi deploy lên Web App:

   ```powershell
   dotnet publish src/PetSpa.Api -c Release -o artifacts/publish
   ```

### 4. Kiểm tra sau deploy

- `GET /health/ready` trả 200; `/swagger` không mở được.
- Đăng nhập bằng admin mới thành công; đăng nhập bằng tài khoản mẫu bị từ chối.
- Mở danh sách khách và hàng chờ trên WPF.
- Cấp một mã kích hoạt, khởi động lại Web App, rồi dùng mã đó trong vòng 15 phút. Mã còn dùng được nghĩa là khóa Data Protection được lưu đúng.

### 5. Quay lui

Deploy lại gói cũ. Nếu dữ liệu hỏng, dừng API rồi phục hồi bản sao lưu; mọi thay đổi sau lúc sao lưu sẽ mất. Không dùng `Down()` của migration, vì D-23 không khôi phục được trạng thái cũ.

```powershell
pg_restore --clean --if-exists --no-owner --no-privileges --single-transaction --dbname="<host, port, user, dbname của session pooler>" backup/supabase-truoc-deploy.dump
```

> **Khi chạy trên máy:** `appsettings.json` cục bộ đang trỏ thẳng tới Supabase. Đặt biến môi trường `ConnectionStrings__DefaultConnection` sang database thử nghiệm trước khi chạy API hoặc `dotnet ef`.
