# Bộ dữ liệu ban đầu PetSpa

Bộ dữ liệu mẫu dùng để thử API PetSpa trên PostgreSQL. Script nạp dữ liệu liên kết cho 17 bảng thuộc 6 module Auth, Customer, Resource, Booking, Operation và Billing.

## Hồ sơ và tài khoản mẫu

Đăng nhập qua `POST /api/auth/login` bằng số điện thoại và mật khẩu chung `PetSpa-Test-only!2026`.

| Số điện thoại | Hồ sơ | Dữ liệu để thử |
| --- | --- | --- |
| `0900990101` | An · Quản trị viên | Quản trị tài khoản nhân viên |
| `0900990102` | Bình · Quản lý | Quản lý danh mục và điều phối |
| `0900990103` | Chi · Lễ tân | Tra cứu lịch hẹn và bàn giao phiên |
| `0900990104` | Duy · Nhân viên | Ca làm, phiên được giao và thông báo |
| `0900990105` | Hà · Nhân viên | Hồ sơ chờ cấp tài khoản |
| `0900990201` | Lan · Khách hàng | Chó Miso, mèo Sữa và lịch của Lan |
| `0900990202` | Minh · Khách hàng | Chó Mơ và lịch của Minh |
| `0900990203` | Vy · Khách hàng | Mèo Đậu và hồ sơ chờ kích hoạt tài khoản |

## Danh mục dịch vụ

Resource có 7 danh mục, 17 dịch vụ và 34 tùy chọn. Giá mẫu từ 45.000 đến 370.000 VND, thời lượng từ 15 đến 90 phút.

| Danh mục | Dịch vụ mẫu |
| --- | --- |
| Chăm sóc thú cưng | Tắm sấy, cắt tỉa |
| Vệ sinh định kỳ | Cắt móng, vệ sinh tai, vệ sinh răng |
| Chăm sóc da và lông | Chải gỡ rối, chải lông rụng, dưỡng lông |
| Spa thư giãn | Massage nhẹ, dưỡng đệm chân, chườm khăn ấm |
| Gói chăm sóc | Combo vệ sinh cơ bản, combo spa toàn diện |
| Chăm sóc thú cưng nhỏ | Chăm sóc gà cảnh, vệ sinh bể cá, chải lông thú nhỏ |
| Dịch vụ ngừng bán | Gói cũ |

- Dùng `GET /api/services?keyword=Combo&activeOnly=true` để tìm các gói chăm sóc.
- Lấy ID dịch vụ **Cắt móng** từ kết quả SQL rồi gọi `GET /api/services/{id}/options?species=DOG&weight=10&activeOnly=true` để thử khoảng cân nặng từ 10 kg trở lên. Các tùy chọn cho `CHICKEN`, `FISH` và `OTHER` để trống cả hai giới hạn cân nặng.
- Dùng `activeOnly=true` để thử lọc tùy chọn massage cho mèo từ 10,01 kg đang ngừng bán và tùy chọn thuộc dịch vụ **Chườm khăn ấm** đã ngừng nhận đặt.

## Lịch hẹn mẫu

| Lịch hẹn | Thú cưng | Trạng thái | Dữ liệu liên quan |
| --- | --- | --- | --- |
| Chờ xác nhận | Miso | `PENDING` | Một dịch vụ tắm sấy |
| Chờ bàn giao | Sữa | `CONFIRMED` | Đã check-in, sẵn sàng tạo phiên |
| Đang thực hiện | Miso | `CONFIRMED` | Hai phiên tắm sấy và cắt tỉa, đã phân công cho Duy |
| Chờ lập hóa đơn | Miso | `COMPLETED` | Phiên đã hoàn tất, sẵn sàng lập hóa đơn |
| Đã có hóa đơn | Sữa | `COMPLETED` | Hóa đơn `UNPAID` |
| Đã thanh toán | Mơ | `COMPLETED` | Hóa đơn `PAID` và thanh toán tiền mặt thành công; lịch dừng ở `COMPLETED` (D-23) |
| Đã hủy | Mơ | `CANCELLED` | Dịch vụ đi kèm đã hủy |

## Nạp dữ liệu

1. Áp dụng migration cho cả sáu module trên database thử nghiệm mà API sử dụng. [Hướng dẫn khởi tạo cơ sở dữ liệu](../../README.md#khởi-tạo-cơ-sở-dữ-liệu)
2. Sao chép toàn bộ khối SQL bên dưới vào trình soạn thảo SQL của PostgreSQL hoặc Supabase và chạy. Câu truy vấn cuối trả về ID mẫu để gọi API. [Tệp SQL để chạy bằng psql](seed-test-data.sql)
3. Đăng nhập bằng tài khoản lễ tân để thử `GET /api/bookings` và `GET /api/service-sessions/current`. Dùng tài khoản nhân viên Duy để thử `GET /api/me/service-sessions` và `GET /api/me/notifications`.

Mốc giờ của lịch và ca làm được tính từ lần nạp đầu tiên. Nếu đã nạp bản trước, chạy lại toàn bộ script để bổ sung Resource. Script kiểm tra hai danh mục mốc `[TEST] Chăm sóc thú cưng` và `[TEST] Chăm sóc thú cưng nhỏ` để giữ dữ liệu đã chỉnh qua API ở các lần chạy sau.

## SQL

```sql
-- Chạy trên database PetSpa thử nghiệm sau khi áp dụng migration của cả sáu module.
-- Mật khẩu chung của các tài khoản mẫu: PetSpa-Test-only!2026
BEGIN;
SELECT pg_advisory_xact_lock(17451, 1);

DO $seed$
DECLARE
    seed_at constant timestamptz := now();
    seed_date constant date := (seed_at AT TIME ZONE 'UTC')::date;
    password_hash constant text := 'AQAAAAIAAYagAAAAEHXNrcpRhiO8LvDNb0O9yBrXv4MO8h1z3ERmC69gnpYikDnRxqQjI3wOqRHmeVoCWQ==';
    grooming_category_id bigint;
    archived_category_id bigint;
BEGIN
    -- Dùng danh mục mẫu làm mốc để chạy lại mà vẫn giữ các thay đổi khi test API.
    IF EXISTS (SELECT 1 FROM resource.category WHERE name = '[TEST] Chăm sóc thú cưng') THEN
        RAISE NOTICE 'Dữ liệu PetSpa mẫu đã được tạo.';
        RETURN;
    END IF;

    INSERT INTO operation.staff (fullname, gender, email, phone, position, role, access_stamp)
    SELECT s.fullname, 'OTHER', s.email, s.phone, s.position, s.role, gen_random_uuid()
    FROM (VALUES
        ('[TEST] An',   'admin@petspa.example.test',   '0900990101', 'Quản trị',  'ADMIN'),
        ('[TEST] Bình', 'manager@petspa.example.test', '0900990102', 'Quản lý', 'MANAGER'),
        ('[TEST] Chi',  'desk@petspa.example.test',    '0900990103', 'Lễ tân',   'RECEPTIONIST'),
        ('[TEST] Duy',  'staff@petspa.example.test',   '0900990104', 'Kỹ thuật', 'STAFF'),
        ('[TEST] Hà',   'new@petspa.example.test',     '0900990105', 'Kỹ thuật', 'STAFF')
    ) AS s(fullname, email, phone, position, role);

    INSERT INTO customer.customer (fullname, email, phone, access_stamp)
    SELECT c.fullname, c.email, c.phone, gen_random_uuid()
    FROM (VALUES
        ('[TEST] Lan',  'lan@petspa.example.test',  '0900990201'),
        ('[TEST] Minh', 'minh@petspa.example.test', '0900990202'),
        ('[TEST] Vy',   'vy@petspa.example.test',   '0900990203')
    ) AS c(fullname, email, phone);

    INSERT INTO petspa_auth.accounts (login_phone, password_hash, staff_id, customer_id)
    SELECT phone, password_hash, id, NULL::bigint
    FROM operation.staff
    WHERE phone IN ('0900990101', '0900990102', '0900990103', '0900990104')
    UNION ALL
    SELECT phone, password_hash, NULL::bigint, "Id"
    FROM customer.customer
    WHERE phone IN ('0900990201', '0900990202');

    INSERT INTO customer.pet (customer_id, name, species, weight, gender, special_note)
    SELECT c."Id", p.name, p.species, p.weight, p.gender, p.special_note
    FROM (VALUES
        ('0900990201', 'Miso', 'DOG',  7.50, 'MALE',   'Nhạy cảm với tiếng máy sấy.'),
        ('0900990201', 'Sữa',  'CAT',  4.20, 'FEMALE', 'Dùng khăn riêng.'),
        ('0900990202', 'Mơ',   'DOG', 12.80, 'FEMALE', NULL),
        ('0900990203', 'Đậu',  'CAT',  3.80, 'MALE',   NULL)
    ) AS p(phone, name, species, weight, gender, special_note)
    JOIN customer.customer AS c ON c.phone = p.phone;

    INSERT INTO resource.category (name, description)
    VALUES ('[TEST] Chăm sóc thú cưng', 'Danh mục mẫu dùng khi thử đặt lịch.')
    RETURNING id INTO grooming_category_id;

    INSERT INTO resource.category (name, status)
    VALUES ('[TEST] Dịch vụ ngừng bán', 'INACTIVE')
    RETURNING id INTO archived_category_id;

    INSERT INTO resource.service (category_id, service_name, status)
    VALUES (grooming_category_id, '[TEST] Tắm sấy', 'ACTIVE'),
           (grooming_category_id, '[TEST] Cắt tỉa', 'ACTIVE'),
           (archived_category_id, '[TEST] Gói cũ', 'INACTIVE');

    INSERT INTO resource.service_options (service_id, species, min_weight, max_weight, duration_minutes, unit_price, status)
    SELECT s.id, o.species, o.min_weight, o.max_weight, o.duration, o.price, o.status
    FROM (VALUES
        ('[TEST] Tắm sấy', 'DOG',  0,  9.99, 30, 120000, 'ACTIVE'),
        ('[TEST] Tắm sấy', 'DOG', 10, 25.00, 40, 180000, 'ACTIVE'),
        ('[TEST] Tắm sấy', 'CAT',  0, 10.00, 30, 150000, 'ACTIVE'),
        ('[TEST] Cắt tỉa', 'DOG',  0, 25.00, 45, 200000, 'ACTIVE'),
        ('[TEST] Gói cũ',  'DOG',  0, 25.00, 60,  90000, 'INACTIVE')
    ) AS o(service_name, species, min_weight, max_weight, duration, price, status)
    JOIN resource.service AS s ON s.service_name = o.service_name
        AND s.category_id IN (grooming_category_id, archived_category_id);

    INSERT INTO operation.room (room_name, room_type, status)
    VALUES ('[TEST] Phòng tắm', 'WASHING', 'AVAILABLE'),
           ('[TEST] Phòng cắt tỉa', 'GROOMING', 'AVAILABLE'),
           ('[TEST] Phòng bảo trì', 'WASHING', 'MAINTENANCE');

    INSERT INTO operation.staff_shift (staff_id, shift_date, start_time, end_time, status, started_at)
    SELECT s.id, seed_date + days.day_offset, TIME '00:00', TIME '23:59:59',
           CASE WHEN s.phone = '0900990104' AND days.day_offset = 0 THEN 'WORKING' ELSE 'SCHEDULED' END,
           CASE WHEN s.phone = '0900990104' AND days.day_offset = 0
                THEN greatest(seed_at - INTERVAL '2 hours', seed_date::timestamp AT TIME ZONE 'UTC') END
    FROM operation.staff AS s
    CROSS JOIN (VALUES (0), (1)) AS days(day_offset)
    WHERE s.phone IN ('0900990104', '0900990105');

    INSERT INTO booking.booking
        (customer_id, pet_id, booking_time, contact_name, contact_phone, status, note, check_in, check_out,
         cancelled_at, created_at, updated_at)
    SELECT c."Id", p."Id", seed_at + b.time_offset, c.fullname, c.phone, b.status, b.note,
           CASE WHEN b.checked_in THEN seed_at + b.time_offset END,
           CASE WHEN b.status = 'COMPLETED' THEN seed_at + b.time_offset + INTERVAL '1 hour' END,
           CASE WHEN b.status = 'CANCELLED' THEN seed_at + b.time_offset - INTERVAL '1 hour' END,
           least(seed_at, seed_at + b.time_offset - INTERVAL '2 hours'), seed_at
    FROM (VALUES
        ('0900990201', 'Miso', '[TEST] Chờ xác nhận',   'PENDING',   INTERVAL '1 day',     false),
        ('0900990201', 'Sữa',  '[TEST] Chờ bàn giao',   'CONFIRMED', INTERVAL '-5 mins',   true),
        ('0900990201', 'Miso', '[TEST] Đang thực hiện', 'CONFIRMED', INTERVAL '-20 mins',  true),
        ('0900990201', 'Miso', '[TEST] Chờ lập hóa đơn','COMPLETED', INTERVAL '-1 day',    true),
        ('0900990201', 'Sữa',  '[TEST] Đã có hóa đơn',  'COMPLETED', INTERVAL '-2 days',   true),
        ('0900990202', 'Mơ',   '[TEST] Đã thanh toán',  'COMPLETED', INTERVAL '-3 days',   true),
        ('0900990202', 'Mơ',   '[TEST] Đã hủy',        'CANCELLED', INTERVAL '-4 days',   false)
    ) AS b(phone, pet_name, note, status, time_offset, checked_in)
    JOIN customer.customer AS c ON c.phone = b.phone
    JOIN customer.pet AS p ON p.customer_id = c."Id" AND p.name = b.pet_name;

    INSERT INTO booking.booking_details (booking_id, service_options_id, unit_price, status)
    SELECT b.id, o.id, o.unit_price,
           CASE
               WHEN b.status = 'COMPLETED' THEN 'COMPLETED'
               WHEN b.status = 'CANCELLED' THEN 'CANCELLED'
               WHEN b.note = '[TEST] Đang thực hiện' AND s.service_name = '[TEST] Tắm sấy' THEN 'WORKING'
               ELSE 'ASSIGNED'
           END
    FROM booking.booking AS b
    JOIN customer.pet AS p ON p."Id" = b.pet_id
    JOIN resource.service AS s ON s.category_id = grooming_category_id
        AND (s.service_name = '[TEST] Tắm sấy' OR b.note = '[TEST] Đang thực hiện')
    JOIN resource.service_options AS o ON o.service_id = s.id AND o.species = p.species
        AND p.weight BETWEEN o.min_weight AND o.max_weight
    WHERE b.contact_phone IN ('0900990201', '0900990202') AND b.note LIKE '[TEST] %';

    UPDATE booking.booking AS b
    SET sessions_created_at = b.check_in
    WHERE EXISTS (SELECT 1 FROM booking.booking_details AS d WHERE d.booking_id = b.id)
        AND b.contact_phone IN ('0900990201', '0900990202') AND b.note LIKE '[TEST] %'
        AND (b.status = 'COMPLETED' OR b.note = '[TEST] Đang thực hiện');

    UPDATE booking.booking_details AS d
    SET handed_off_at = b.sessions_created_at
    FROM booking.booking AS b
    WHERE b.id = d.booking_id AND b.sessions_created_at IS NOT NULL
        AND b.contact_phone IN ('0900990201', '0900990202') AND b.note LIKE '[TEST] %';

    INSERT INTO operation.service_session
        (booking_details_id, room_id, status, expected_start_at, expected_finish_at,
         started_at, finished_at, created_at, updated_at)
    SELECT d.id, r.id,
           CASE d.status WHEN 'COMPLETED' THEN 'COMPLETED' WHEN 'WORKING' THEN 'IN_PROGRESS' ELSE 'WAITING' END,
           plan.start_at, plan.start_at + make_interval(mins => o.duration_minutes),
           CASE WHEN d.status IN ('WORKING', 'COMPLETED') THEN plan.start_at END,
           CASE WHEN d.status = 'COMPLETED' THEN plan.start_at + make_interval(mins => o.duration_minutes) END,
           b.sessions_created_at, seed_at
    FROM booking.booking AS b
    JOIN booking.booking_details AS d ON d.booking_id = b.id
    JOIN resource.service_options AS o ON o.id = d.service_options_id
    JOIN resource.service AS s ON s.id = o.service_id AND s.category_id = grooming_category_id
    JOIN operation.room AS r ON r.room_name = CASE s.service_name
        WHEN '[TEST] Tắm sấy' THEN '[TEST] Phòng tắm' ELSE '[TEST] Phòng cắt tỉa' END
    CROSS JOIN LATERAL (
        SELECT b.check_in + CASE WHEN s.service_name = '[TEST] Cắt tỉa'
            THEN INTERVAL '30 mins' ELSE INTERVAL '0 mins' END AS start_at
    ) AS plan
    WHERE b.contact_phone IN ('0900990201', '0900990202') AND b.sessions_created_at IS NOT NULL;

    INSERT INTO operation.staff_assignment (service_session_id, staff_id, assigned_at)
    SELECT ss.id, s.id, b.sessions_created_at
    FROM operation.service_session AS ss
    JOIN booking.booking_details AS sd ON sd.id = ss.booking_details_id JOIN booking.booking AS b ON b.id = sd.booking_id
    JOIN operation.staff AS s ON s.phone = '0900990104'
    WHERE b.contact_phone = '0900990201' AND b.note = '[TEST] Đang thực hiện';

    INSERT INTO operation.staff_notification (staff_assignment_id, type, title, message, read_at, created_at)
    SELECT a.id, 'ASSIGNED', 'Bạn có phiên dịch vụ mới', r.room_name,
           CASE WHEN ss.status = 'IN_PROGRESS' THEN seed_at END, a.assigned_at
    FROM operation.staff_assignment AS a
    JOIN operation.service_session AS ss ON ss.id = a.service_session_id
    JOIN operation.room AS r ON r.id = ss.room_id
    JOIN booking.booking_details AS sd ON sd.id = ss.booking_details_id JOIN booking.booking AS b ON b.id = sd.booking_id
    JOIN operation.staff AS s ON s.id = a.staff_id AND s.phone = '0900990104'
    WHERE b.contact_phone = '0900990201' AND b.note = '[TEST] Đang thực hiện';

    INSERT INTO billing.invoice (booking_id, subtotal, discount_amount, total_amount, status, created_at, updated_at, paid_at)
    SELECT b.id, sum(d.unit_price), 0, sum(d.unit_price),
           CASE WHEN b.note = '[TEST] Đã thanh toán' THEN 'PAID' ELSE 'UNPAID' END, b.check_out, b.check_out,
           CASE WHEN b.note = '[TEST] Đã thanh toán' THEN b.check_out END
    FROM booking.booking AS b
    JOIN booking.booking_details AS d ON d.booking_id = b.id
    WHERE b.contact_phone IN ('0900990201', '0900990202')
        AND b.note IN ('[TEST] Đã có hóa đơn', '[TEST] Đã thanh toán')
    GROUP BY b.id;

    INSERT INTO billing.invoice_item (invoice_id, booking_details_id, description, unit_price)
    SELECT i.id, d.id, s.service_name, d.unit_price
    FROM billing.invoice AS i
    JOIN booking.booking_details AS d ON d.booking_id = i.booking_id
    JOIN resource.service_options AS o ON o.id = d.service_options_id
    JOIN resource.service AS s ON s.id = o.service_id AND s.category_id = grooming_category_id;

    INSERT INTO billing.payment (invoice_id, amount, payment_method, status, transaction_reference, paid_at, created_at, updated_at)
    SELECT i.id, i.total_amount, 'CASH', 'SUCCESS', 'PETSPA-TEST-CASH-001',
           i.paid_at, i.paid_at, i.paid_at
    FROM billing.invoice AS i
    JOIN booking.booking AS b ON b.id = i.booking_id
    WHERE b.contact_phone = '0900990202' AND b.note = '[TEST] Đã thanh toán';

    IF (SELECT count(*) FROM booking.booking
        WHERE contact_phone IN ('0900990201', '0900990202') AND note LIKE '[TEST] %') <> 7
       OR (SELECT count(*) FROM operation.service_session AS ss
           JOIN booking.booking_details AS sd ON sd.id = ss.booking_details_id JOIN booking.booking AS b ON b.id = sd.booking_id
           WHERE b.contact_phone IN ('0900990201', '0900990202') AND b.note LIKE '[TEST] %') <> 5 THEN
        RAISE EXCEPTION 'Tạo dữ liệu PetSpa mẫu không đủ lịch hoặc phiên dịch vụ.';
    END IF;
END;
$seed$;

-- Nạp riêng danh mục bổ sung để dùng được cả trên database đã chạy bộ mẫu ban đầu.
DO $resource_seed$
BEGIN
    IF EXISTS (SELECT 1 FROM resource.category WHERE name = '[TEST] Chăm sóc thú cưng nhỏ') THEN
        RAISE NOTICE 'Danh mục Resource mở rộng đã được tạo.';
        RETURN;
    END IF;

    INSERT INTO resource.category (name, description)
    VALUES ('[TEST] Vệ sinh định kỳ', 'Chăm sóc móng, tai và răng.'),
           ('[TEST] Chăm sóc da và lông', 'Gỡ rối, chải lông rụng và dưỡng lông.'),
           ('[TEST] Spa thư giãn', 'Massage và chăm sóc đệm chân.'),
           ('[TEST] Gói chăm sóc', 'Gói kết hợp nhiều dịch vụ.'),
           ('[TEST] Chăm sóc thú cưng nhỏ', 'Dịch vụ cho gà cảnh, cá và thú nhỏ.');

    WITH added_services AS (
        INSERT INTO resource.service (category_id, service_name, description, status)
        SELECT c.id, '[TEST] ' || s.service_name, s.description, s.status
        FROM (VALUES
            ('[TEST] Vệ sinh định kỳ', 'Cắt móng', 'Cắt và dũa móng.', 'ACTIVE'),
            ('[TEST] Vệ sinh định kỳ', 'Vệ sinh tai', 'Làm sạch vành tai.', 'ACTIVE'),
            ('[TEST] Vệ sinh định kỳ', 'Vệ sinh răng', 'Chải răng cơ bản.', 'ACTIVE'),
            ('[TEST] Chăm sóc da và lông', 'Chải gỡ rối', 'Gỡ các búi lông rối.', 'ACTIVE'),
            ('[TEST] Chăm sóc da và lông', 'Chải lông rụng', 'Chải lớp lông đã rụng.', 'ACTIVE'),
            ('[TEST] Chăm sóc da và lông', 'Dưỡng lông', 'Ủ và xả lông.', 'ACTIVE'),
            ('[TEST] Spa thư giãn', 'Massage nhẹ', 'Xoa bóp thư giãn.', 'ACTIVE'),
            ('[TEST] Spa thư giãn', 'Dưỡng đệm chân', 'Vệ sinh và dưỡng đệm chân.', 'ACTIVE'),
            ('[TEST] Spa thư giãn', 'Chườm khăn ấm', 'Dịch vụ đã ngừng nhận đặt.', 'INACTIVE'),
            ('[TEST] Gói chăm sóc', 'Combo vệ sinh cơ bản', 'Tắm sấy, cắt móng và vệ sinh tai.', 'ACTIVE'),
            ('[TEST] Gói chăm sóc', 'Combo spa toàn diện', 'Tắm sấy, dưỡng lông và vệ sinh cơ bản.', 'ACTIVE'),
            ('[TEST] Chăm sóc thú cưng nhỏ', 'Chăm sóc gà cảnh', 'Vệ sinh lông và chân.', 'ACTIVE'),
            ('[TEST] Chăm sóc thú cưng nhỏ', 'Vệ sinh bể cá', 'Vệ sinh bể cá cảnh.', 'ACTIVE'),
            ('[TEST] Chăm sóc thú cưng nhỏ', 'Chải lông thú nhỏ', 'Chải lông cho thỏ và thú nhỏ.', 'ACTIVE')
        ) AS s(category_name, service_name, description, status)
        JOIN resource.category AS c ON c.name = s.category_name
        RETURNING id, service_name
    )
    INSERT INTO resource.service_options (service_id, species, min_weight, max_weight, duration_minutes, unit_price, status)
    SELECT s.id, o.species, o.min_weight, o.max_weight, o.duration, o.price, o.status
    FROM (VALUES
        ('Cắt móng',             'DOG',    0.00,  9.99, 15,  45000, 'ACTIVE'),
        ('Cắt móng',             'DOG',   10.00,  NULL, 20,  65000, 'ACTIVE'),
        ('Cắt móng',             'CAT',    NULL,  NULL, 15,  55000, 'ACTIVE'),
        ('Vệ sinh tai',          'DOG',    NULL,  NULL, 15,  50000, 'ACTIVE'),
        ('Vệ sinh tai',          'CAT',    NULL,  NULL, 15,  60000, 'ACTIVE'),
        ('Vệ sinh răng',         'DOG',    NULL,  NULL, 20,  70000, 'ACTIVE'),
        ('Vệ sinh răng',         'CAT',    NULL,  NULL, 20,  85000, 'ACTIVE'),
        ('Chải gỡ rối',          'DOG',    0.00, 10.00, 30, 100000, 'ACTIVE'),
        ('Chải gỡ rối',          'DOG',   10.01, 20.00, 45, 160000, 'ACTIVE'),
        ('Chải gỡ rối',          'DOG',   20.01,  NULL, 60, 230000, 'ACTIVE'),
        ('Chải gỡ rối',          'CAT',    0.00,  8.00, 30, 140000, 'ACTIVE'),
        ('Chải lông rụng',       'DOG',    NULL,  NULL, 35, 120000, 'ACTIVE'),
        ('Chải lông rụng',       'CAT',    NULL,  NULL, 30, 110000, 'ACTIVE'),
        ('Dưỡng lông',           'DOG',    NULL, 12.00, 25,  95000, 'ACTIVE'),
        ('Dưỡng lông',           'DOG',   12.01,  NULL, 35, 145000, 'ACTIVE'),
        ('Dưỡng lông',           'CAT',    NULL,  NULL, 25, 115000, 'ACTIVE'),
        ('Massage nhẹ',         'DOG',    NULL,  NULL, 20,  90000, 'ACTIVE'),
        ('Massage nhẹ',         'CAT',    NULL, 10.00, 15,  80000, 'ACTIVE'),
        ('Massage nhẹ',         'CAT',   10.01,  NULL, 25, 120000, 'INACTIVE'),
        ('Dưỡng đệm chân',       'DOG',    NULL,  NULL, 15,  65000, 'ACTIVE'),
        ('Dưỡng đệm chân',       'CAT',    NULL,  NULL, 15,  75000, 'ACTIVE'),
        ('Chườm khăn ấm',        'DOG',    NULL,  NULL, 20,  70000, 'ACTIVE'),
        ('Combo vệ sinh cơ bản', 'DOG',    NULL,  NULL, 55, 210000, 'ACTIVE'),
        ('Combo vệ sinh cơ bản', 'CAT',    NULL,  NULL, 50, 230000, 'ACTIVE'),
        ('Combo spa toàn diện',  'DOG',    NULL,  NULL, 90, 370000, 'ACTIVE'),
        ('Combo spa toàn diện',  'CAT',    NULL,  NULL, 80, 340000, 'ACTIVE'),
        ('Chăm sóc gà cảnh',     'CHICKEN', NULL, NULL, 25, 130000, 'ACTIVE'),
        ('Vệ sinh bể cá',        'FISH',   NULL,  NULL, 40, 180000, 'ACTIVE'),
        ('Chải lông thú nhỏ',    'OTHER',  NULL,  NULL, 20, 100000, 'ACTIVE')
    ) AS o(service_name, species, min_weight, max_weight, duration, price, status)
    JOIN added_services AS s ON s.service_name = '[TEST] ' || o.service_name;
END;
$resource_seed$;

COMMIT;

-- ID được cấp theo sequence hiện tại. Dùng kết quả này khi gọi API theo ID.
SELECT 'customer' AS entity, "Id" AS id, fullname || ' / ' || phone AS sample, status
FROM customer.customer WHERE phone IN ('0900990201', '0900990202', '0900990203')
UNION ALL
SELECT 'pet', p."Id", p.name, p.status
FROM customer.pet AS p JOIN customer.customer AS c ON c."Id" = p.customer_id
WHERE c.phone IN ('0900990201', '0900990202', '0900990203')
UNION ALL
SELECT 'staff', id, fullname || ' / ' || phone, role
FROM operation.staff WHERE phone IN ('0900990101', '0900990102', '0900990103', '0900990104', '0900990105')
UNION ALL
SELECT 'room', id, room_name, status FROM operation.room WHERE room_name LIKE '[TEST] %'
UNION ALL
SELECT 'category', id, name, status FROM resource.category WHERE name LIKE '[TEST] %'
UNION ALL
SELECT 'service', id, service_name, status FROM resource.service WHERE service_name LIKE '[TEST] %'
UNION ALL
SELECT 'service-option', o.id,
       format('%s / %s / kg %s–%s / %s phút / %s VND', s.service_name, o.species,
              coalesce(o.min_weight::text, '*'), coalesce(o.max_weight::text, '*'), o.duration_minutes, o.unit_price),
       o.status
FROM resource.service_options AS o JOIN resource.service AS s ON s.id = o.service_id
WHERE s.service_name LIKE '[TEST] %'
UNION ALL
SELECT 'booking', id, note, status FROM booking.booking
WHERE contact_phone IN ('0900990201', '0900990202') AND note LIKE '[TEST] %'
UNION ALL
SELECT 'booking-detail', d.id, b.note || ' / booking ' || b.id, d.status
FROM booking.booking_details AS d JOIN booking.booking AS b ON b.id = d.booking_id
WHERE b.contact_phone IN ('0900990201', '0900990202') AND b.note LIKE '[TEST] %'
UNION ALL
SELECT 'session', ss.id, b.note || ' / booking ' || b.id, ss.status
FROM operation.service_session AS ss JOIN booking.booking_details AS sd ON sd.id = ss.booking_details_id JOIN booking.booking AS b ON b.id = sd.booking_id
WHERE b.contact_phone IN ('0900990201', '0900990202') AND b.note LIKE '[TEST] %'
UNION ALL
SELECT 'staff-shift', sh.id, s.phone || ' / ' || sh.shift_date, sh.status
FROM operation.staff_shift AS sh JOIN operation.staff AS s ON s.id = sh.staff_id
WHERE s.phone IN ('0900990104', '0900990105')
UNION ALL
SELECT 'notification', n.id, n.title || ' / session ' || a.service_session_id,
       CASE WHEN n.read_at IS NOT NULL THEN 'READ' ELSE 'UNREAD' END
FROM operation.staff_notification AS n
JOIN operation.staff_assignment AS a ON a.id = n.staff_assignment_id
JOIN operation.staff AS s ON s.id = a.staff_id
WHERE s.phone = '0900990104'
UNION ALL
SELECT 'invoice', i.id, b.note || ' / booking ' || b.id, i.status
FROM billing.invoice AS i JOIN booking.booking AS b ON b.id = i.booking_id
WHERE b.contact_phone IN ('0900990201', '0900990202') AND b.note LIKE '[TEST] %'
ORDER BY entity, id;
```
