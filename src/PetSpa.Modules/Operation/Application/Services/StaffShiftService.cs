// Xử lý quản lý lịch ca và ghi nhận thời điểm làm việc thực tế.
using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using PetSpa.Modules.Operation.Application.Abstractions;
using PetSpa.Modules.Operation.Domain.Entities;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.Modules.Operation.Endpoints.Requests;
using PetSpa.Modules.Operation.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Application.Services
{
    internal class StaffShiftService(IStaffShiftRepository staffShiftRepository)
    {
        private const int DefaultPageSize = 20;
        private const int MaxPageSize = 100;

        // Tên trạng thái client được gửi trong bộ lọc (không phân biệt hoa thường).
        // Dùng bảng tra thay cho Enum.TryParse vì Enum.TryParse còn nhận cả số như "1".
        private static readonly Dictionary<string, StaffShiftStatus> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            [nameof(StaffShiftStatus.SCHEDULED)] = StaffShiftStatus.SCHEDULED,
            [nameof(StaffShiftStatus.WORKING)] = StaffShiftStatus.WORKING,
            [nameof(StaffShiftStatus.COMPLETED)] = StaffShiftStatus.COMPLETED,
            [nameof(StaffShiftStatus.CANCELLED)] = StaffShiftStatus.CANCELLED,
        };

        // OPS-21: ca của nhân viên đang đăng nhập trong khoảng ngày; ca đang làm luôn có mặt để kết thúc được.
        public async Task<Result<IReadOnlyList<StaffShiftResponse>>> GetMyStaffShiftsAsync(
            DateOnly? from,
            DateOnly? to,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Chỉ tài khoản nhân viên (có mã nhân viên) mới xem được ca của mình.
            var staffId = currentUser.GetStaffId();
            if (staffId is null)
                return Result<IReadOnlyList<StaffShiftResponse>>.Forbidden("Chỉ tài khoản nhân viên mới có quyền xem ca làm của mình.");

            // 2. Kiểm tra khoảng ngày (mặc định quanh hôm nay).
            if (!PersonalDateWindow.TryRead(from, to, BusinessTime.Today, out var window, out var errors))
                return Result<IReadOnlyList<StaffShiftResponse>>.ValidationFailed(errors);

            // 3. Đọc ca trong khoảng ngày.
            var shifts = await staffShiftRepository.GetByStaffIdAsync(staffId.Value, window, ct);
            return Result<IReadOnlyList<StaffShiftResponse>>.Success(shifts);
        }

        /// <summary>
        /// OPS-03 &amp; OPS-03A: Lấy danh sách ca làm có lọc và phân trang bằng cursor.
        /// </summary>
        public async Task<Result<PagedStaffShiftResponse>> GetPageAsync(
            DateOnly? date,
            long? staffId,
            string? status,
            string? cursor,
            int? pageSize,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Chỉ quản lý/admin được xem danh sách ca.
            if (!currentUser.CanManageStaff())
                return Result<PagedStaffShiftResponse>.Forbidden("Bạn không có quyền xem danh sách ca làm.");

            // 2. Kiểm tra ngày, mã nhân viên, trạng thái, kích thước trang và cursor.
            var errors = new Dictionary<string, string[]>();
            var effectivePageSize = pageSize ?? DefaultPageSize;
            StaffShiftStatus? parsedStatus = null;
            StaffShiftCursor? after = null;

            if (date.HasValue && (date.Value == DateOnly.MinValue || date.Value == DateOnly.MaxValue))
                errors["date"] = ["Ngày làm việc không hợp lệ."];

            if (staffId.HasValue && staffId.Value <= 0)
                errors["staffId"] = ["Mã nhân viên phải lớn hơn 0."];

            if (status is not null)
            {
                if (TryParseShiftStatus(status, out var validStatus))
                    parsedStatus = validStatus;
                else
                    errors["status"] = ["Trạng thái ca làm không hợp lệ. Chỉ chấp nhận: SCHEDULED, WORKING, COMPLETED, CANCELLED."];
            }

            if (pageSize.HasValue && (pageSize.Value <= 0 || pageSize.Value > MaxPageSize))
                errors["pageSize"] = [$"Số bản ghi mỗi trang phải từ 1 đến {MaxPageSize}."];

            if (cursor is not null && !TryDecodeCursor(cursor, out after))
                errors["cursor"] = ["Cursor không hợp lệ."];

            if (errors.Count > 0)
                return Result<PagedStaffShiftResponse>.ValidationFailed(errors);

            // 3. Đọc dư một dòng (pageSize + 1) để biết còn trang sau hay không.
            var rows = await staffShiftRepository.GetPageAsync(
                date,
                staffId,
                parsedStatus,
                after,
                effectivePageSize + 1,
                ct);

            // 4. Còn trang sau thì bỏ dòng dư và tạo cursor từ dòng cuối của trang này.
            if (rows.Count <= effectivePageSize)
                return Result<PagedStaffShiftResponse>.Success(new PagedStaffShiftResponse(rows, null));

            var items = rows.Take(effectivePageSize).ToArray();
            var nextCursor = EncodeCursor(items[^1]);
            return Result<PagedStaffShiftResponse>.Success(new PagedStaffShiftResponse(items, nextCursor));
        }

        /// <summary>
        /// OPS-03B: Tạo ca làm mới ở trạng thái SCHEDULED.
        /// </summary>
        public async Task<Result<StaffShiftResponse>> CreateAsync(
            CreateStaffShiftRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Kiểm tra quyền quản lý.
            if (!currentUser.CanManageStaff())
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền tạo ca làm.");

            // 2. Kiểm tra dữ liệu ca mới.
            if (request is null)
                return Result<StaffShiftResponse>.BadRequest("message", "Dữ liệu tạo ca làm không được để trống.");

            var errors = new Dictionary<string, string[]>();
            if (request.StaffId <= 0)
                errors["staffId"] = ["Mã nhân viên phải lớn hơn 0."];

            ValidateShiftDateAndTime(request.ShiftDate, request.StartTime, request.EndTime, errors);

            if (errors.Count > 0)
                return Result<StaffShiftResponse>.ValidationFailed(errors);

            // 3. Mở giao dịch và khóa nhân viên; chỉ lập ca cho nhân viên đang hoạt động có vai trò STAFF (người thực hiện dịch vụ).
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var staffInfo = await staffShiftRepository.GetStaffForUpdateAsync(request.StaffId, ct);
            if (staffInfo is null)
                return Result<StaffShiftResponse>.NotFound("Không tìm thấy nhân viên.");

            if (staffInfo.Status != StaffStatus.ACTIVE)
                return Result<StaffShiftResponse>.UnActive("staffId", "Chỉ có thể tạo ca làm cho nhân viên đang hoạt động (ACTIVE).");

            if (staffInfo.Role != StaffRole.STAFF)
                return Result<StaffShiftResponse>.Conflict("staffId", "Chỉ nhân viên có vai trò STAFF mới được xếp ca làm.");

            // 4. Ca mới không được trùng giờ với ca hiện có của nhân viên.
            var hasOverlap = await staffShiftRepository.HasOverlappingShiftAsync(
                request.StaffId,
                request.ShiftDate,
                request.StartTime,
                request.EndTime,
                excludeShiftId: null,
                ct);

            if (hasOverlap)
                return Result<StaffShiftResponse>.Conflict("Nhân viên đã có ca làm trùng khung giờ trong ngày này.");

            // 5. Tạo ca ở trạng thái SCHEDULED, lưu và xác nhận giao dịch.
            var now = DateTime.UtcNow;
            var shift = new StaffShift
            {
                StaffId = request.StaffId,
                ShiftDate = request.ShiftDate,
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                Status = StaffShiftStatus.SCHEDULED,
                StartedAt = null,
                FinishedAt = null,
                CreatedAt = now,
                UpdatedAt = now
            };

            await staffShiftRepository.AddAsync(shift, ct);
            await staffShiftRepository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<StaffShiftResponse>.Created(ToResponse(shift, staffInfo.FullName));
        }

        /// <summary>
        /// PATCH ca làm: điều chỉnh lịch (OPS-03C) hoặc chuyển trạng thái vào ca/kết thúc ca (OPS-03E).
        /// Hai nhóm thao tác do hai vai trò khác nhau thực hiện nên không gửi chung trong một yêu cầu.
        /// </summary>
        public Task<Result<StaffShiftResponse>> PatchAsync(
            long id,
            UpdateStaffShiftRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Body phải có ít nhất một trường.
            if (request is null || (!request.HasSchedule && request.Status is null))
                return Task.FromResult(Result<StaffShiftResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa."));

            // 2. Không có status: đây là yêu cầu điều chỉnh lịch ca.
            if (request.Status is null)
                return UpdateAsync(id, request, currentUser, ct);

            // 3. Có status: không được gửi kèm ngày/giờ.
            if (request.HasSchedule)
                return Task.FromResult(Result<StaffShiftResponse>.BadRequest(
                    "status", "Không gửi status cùng ngày hoặc giờ ca; điều chỉnh lịch và chuyển trạng thái là hai yêu cầu riêng."));

            // 4. Chuyển trạng thái: WORKING = vào ca, COMPLETED = kết thúc ca.
            if (request.Status == StaffShiftStatus.WORKING)
                return StartAsync(id, currentUser, ct);
            if (request.Status == StaffShiftStatus.COMPLETED)
                return FinishAsync(id, currentUser, ct);

            return Task.FromResult(Result<StaffShiftResponse>.BadRequest(
                "status", "Trạng thái phải là WORKING (vào ca) hoặc COMPLETED (kết thúc ca); hủy ca dùng DELETE."));
        }

        /// <summary>
        /// OPS-03C: Điều chỉnh ngày hoặc khung giờ của ca làm đang ở trạng thái SCHEDULED; trường không gửi giữ nguyên.
        /// </summary>
        private async Task<Result<StaffShiftResponse>> UpdateAsync(
            long id,
            UpdateStaffShiftRequest? request,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Kiểm tra quyền quản lý, mã ca và nội dung yêu cầu.
            if (!currentUser.CanManageStaff())
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền điều chỉnh ca làm.");

            if (id <= 0)
                return Result<StaffShiftResponse>.BadRequest("id", "Mã ca làm phải lớn hơn 0.");

            if (request is null)
                return Result<StaffShiftResponse>.BadRequest("message", "Dữ liệu điều chỉnh ca làm không được để trống.");

            // 2. Mở giao dịch, khóa nhân viên của ca và đọc ca.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var shift = await staffShiftRepository.GetForUpdateAsync(id, ct);
            if (shift is null)
                return Result<StaffShiftResponse>.NotFound("Không tìm thấy ca làm.");

            // 3. Ghép giá trị mới với lịch đang lưu rồi kiểm tra.
            var shiftDate = request.ShiftDate ?? shift.ShiftDate;
            var startTime = request.StartTime ?? shift.StartTime;
            var endTime = request.EndTime ?? shift.EndTime;

            var errors = new Dictionary<string, string[]>();
            ValidateShiftDateAndTime(shiftDate, startTime, endTime, errors);
            if (errors.Count > 0)
                return Result<StaffShiftResponse>.ValidationFailed(errors);

            // 4. Chỉ ca SCHEDULED (chưa vào ca) mới được điều chỉnh.
            if (shift.Status == StaffShiftStatus.WORKING)
                return Result<StaffShiftResponse>.Conflict(
                    "Ca làm đang thực hiện (WORKING) không thể điều chỉnh để giữ nguyên mốc giờ bắt đầu thực tế.");
            if (shift.Status != StaffShiftStatus.SCHEDULED)
                return Result<StaffShiftResponse>.Conflict(
                    $"Chỉ có thể điều chỉnh ca làm ở trạng thái SCHEDULED (trạng thái hiện tại: {shift.Status}).");

            // 5. Kiểm tra trùng ca, loại ca đang chỉnh sửa khỏi phép so sánh.
            var hasOverlap = await staffShiftRepository.HasOverlappingShiftAsync(
                shift.StaffId,
                shiftDate,
                startTime,
                endTime,
                excludeShiftId: shift.Id,
                ct);

            if (hasOverlap)
                return Result<StaffShiftResponse>.Conflict("Nhân viên đã có ca làm khác trùng khung giờ trong ngày này.");

            // 6. Khung giờ mới phải vẫn bao phủ các phiên đã được giao trong ca cũ.
            //    Ca lưu theo giờ Việt Nam còn phiên lưu UTC, nên đổi giờ ca sang UTC trước khi so sánh (D-12).
            var oldStartUtc = BusinessTime.ToUtc(shift.ShiftDate, shift.StartTime);
            var oldEndUtc = BusinessTime.ToUtc(shift.ShiftDate, shift.EndTime);
            var newStartUtc = BusinessTime.ToUtc(shiftDate, startTime);
            var newEndUtc = BusinessTime.ToUtc(shiftDate, endTime);

            var conflictingSessionIds = await staffShiftRepository.GetConflictingSessionIdsForShiftUpdateAsync(
                shift.StaffId,
                oldStartUtc,
                oldEndUtc,
                newStartUtc,
                newEndUtc,
                ct);

            if (conflictingSessionIds.Count > 0)
            {
                return Result<StaffShiftResponse>.Conflict(
                    $"Khung giờ ca làm mới không còn bao phủ đầy đủ các phiên dịch vụ đã phân công (mã phiên: {string.Join(", ", conflictingSessionIds)}). Vui lòng bố trí lại phiên trước khi điều chỉnh ca.");
            }

            // 7. Áp dụng lịch mới, lưu và xác nhận giao dịch.
            shift.ShiftDate = shiftDate;
            shift.StartTime = startTime;
            shift.EndTime = endTime;
            shift.UpdatedAt = DateTime.UtcNow;

            await staffShiftRepository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<StaffShiftResponse>.Success(ToResponse(shift));
        }

        /// <summary>
        /// OPS-03D: Hủy mềm ca làm (Soft Cancel) bằng cách đặt Status = CANCELLED.
        /// </summary>
        public async Task<Result<bool>> CancelAsync(
            long id,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Kiểm tra quyền quản lý và mã ca cần hủy.
            if (!currentUser.CanManageStaff())
                return Result<bool>.Forbidden("Bạn không có quyền hủy ca làm.");

            if (id <= 0)
                return Result<bool>.BadRequest("id", "Mã ca làm phải lớn hơn 0.");

            // 2. Mở giao dịch, khóa nhân viên của ca và đọc ca.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var shift = await staffShiftRepository.GetForUpdateAsync(id, ct);
            if (shift is null)
                return Result<bool>.NotFound("Không tìm thấy ca làm.");

            // 3. Kiểm tra trạng thái: đã hủy thì trả thành công luôn; ca đang làm hoặc đã xong thì không hủy được.
            if (shift.Status == StaffShiftStatus.CANCELLED)
                return Result<bool>.NoContent();

            if (shift.Status == StaffShiftStatus.WORKING)
                return Result<bool>.Conflict("Ca làm đang thực hiện (WORKING) không thể hủy; vui lòng kết thúc ca để giữ giờ thực tế.");

            if (shift.Status == StaffShiftStatus.COMPLETED)
                return Result<bool>.Conflict("Ca làm đã hoàn tất (COMPLETED), không thể hủy.");

            // 4. Ca không được còn phiên đã phân công trong khung giờ.
            var shiftStartUtc = BusinessTime.ToUtc(shift.ShiftDate, shift.StartTime);
            var shiftEndUtc = BusinessTime.ToUtc(shift.ShiftDate, shift.EndTime);

            var hasActiveAssignments = await staffShiftRepository.HasActiveAssignedSessionsInWindowAsync(
                shift.StaffId,
                shiftStartUtc,
                shiftEndUtc,
                ct);

            if (hasActiveAssignments)
                return Result<bool>.Conflict("Ca vẫn còn phiên phân công, chưa thể hủy.");

            // 5. Đánh dấu đã hủy, lưu và xác nhận giao dịch.
            shift.Status = StaffShiftStatus.CANCELLED;
            shift.UpdatedAt = DateTime.UtcNow;

            await staffShiftRepository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<bool>.NoContent();
        }

        /// <summary>
        /// OPS-03E: Ghi nhận vào ca (SCHEDULED -> WORKING).
        /// </summary>
        private async Task<Result<StaffShiftResponse>> StartAsync(
            long id,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Kiểm tra tài khoản nhân viên và mã ca.
            if (!currentUser.HasStaffRole())
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền ghi nhận vào ca.");

            if (id <= 0)
                return Result<StaffShiftResponse>.BadRequest("id", "Mã ca làm phải lớn hơn 0.");

            // 2. Mở giao dịch, đọc ca và kiểm tra người thao tác có quyền ghi nhận cho ca này.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var shift = await staffShiftRepository.GetForUpdateAsync(id, ct);
            if (shift is null)
                return Result<StaffShiftResponse>.NotFound("Không tìm thấy ca làm.");

            if (!currentUser.CanRecordStaffShift(shift.StaffId))
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền ghi nhận vào ca cho ca làm này.");

            // 3. Đã vào ca rồi thì trả kết quả hiện tại (gọi lại vẫn an toàn); lần đầu thì ca phải SCHEDULED.
            if (shift.Status == StaffShiftStatus.WORKING)
                return Result<StaffShiftResponse>.Success(ToResponse(shift));

            if (shift.Status != StaffShiftStatus.SCHEDULED)
                return Result<StaffShiftResponse>.Conflict($"Không thể vào ca khi ca làm đang ở trạng thái {shift.Status}.");

            // 4. Chuyển sang WORKING, ghi thời điểm vào ca, lưu và xác nhận giao dịch.
            var now = DateTime.UtcNow;
            shift.Status = StaffShiftStatus.WORKING;
            shift.StartedAt ??= now;
            shift.UpdatedAt = now;

            await staffShiftRepository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<StaffShiftResponse>.Success(ToResponse(shift));
        }

        /// <summary>
        /// OPS-03E: Ghi nhận kết thúc ca (WORKING -> COMPLETED).
        /// </summary>
        private async Task<Result<StaffShiftResponse>> FinishAsync(
            long id,
            ClaimsPrincipal currentUser,
            CancellationToken ct)
        {
            // 1. Kiểm tra tài khoản nhân viên và mã ca.
            if (!currentUser.HasStaffRole())
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền ghi nhận kết thúc ca.");

            if (id <= 0)
                return Result<StaffShiftResponse>.BadRequest("id", "Mã ca làm phải lớn hơn 0.");

            // 2. Mở giao dịch, đọc ca và kiểm tra quyền ghi nhận kết thúc.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var shift = await staffShiftRepository.GetForUpdateAsync(id, ct);
            if (shift is null)
                return Result<StaffShiftResponse>.NotFound("Không tìm thấy ca làm.");

            if (!currentUser.CanRecordStaffShift(shift.StaffId))
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền ghi nhận kết thúc ca cho ca làm này.");

            // 3. Đã kết thúc rồi thì trả kết quả hiện tại; lần đầu thì ca phải đang WORKING.
            if (shift.Status == StaffShiftStatus.COMPLETED)
                return Result<StaffShiftResponse>.Success(ToResponse(shift));

            if (shift.Status != StaffShiftStatus.WORKING)
                return Result<StaffShiftResponse>.Conflict($"Chỉ có thể kết thúc ca đang ở trạng thái WORKING (trạng thái hiện tại: {shift.Status}).");

            // 4. Không cho kết thúc ca khi nhân viên vẫn còn phiên đang thực hiện.
            var hasInProgressSessions = await staffShiftRepository.HasInProgressAssignedSessionsAsync(shift.StaffId, ct);
            if (hasInProgressSessions)
                return Result<StaffShiftResponse>.Conflict("Còn phiên dịch vụ đang làm, chưa thể kết thúc ca.");

            // 5. Giờ kết thúc không được sớm hơn giờ vào ca (phòng khi đồng hồ máy chủ lệch).
            var now = DateTime.UtcNow;
            var finishedAt = now;
            if (shift.StartedAt.HasValue && now < shift.StartedAt.Value)
                finishedAt = shift.StartedAt.Value;

            // 6. Chuyển sang COMPLETED, lưu và xác nhận giao dịch.
            shift.Status = StaffShiftStatus.COMPLETED;
            shift.FinishedAt ??= finishedAt;
            shift.UpdatedAt = now;

            await staffShiftRepository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<StaffShiftResponse>.Success(ToResponse(shift));
        }

        // Ghi lỗi nếu ngày hoặc cặp giờ bắt đầu và kết thúc ca không hợp lệ.
        internal static void ValidateShiftDateAndTime(
            DateOnly shiftDate,
            TimeOnly startTime,
            TimeOnly endTime,
            Dictionary<string, string[]> errors)
        {
            if (shiftDate == DateOnly.MinValue || shiftDate == DateOnly.MaxValue)
                errors["shiftDate"] = ["Ngày làm việc không hợp lệ."];

            if (startTime >= endTime)
                errors["time"] = ["Giờ bắt đầu phải nhỏ hơn giờ kết thúc trong cùng một ngày."];
        }

        // Chuyển tên trạng thái thành giá trị ca làm được hỗ trợ.
        private static bool TryParseShiftStatus(string raw, out StaffShiftStatus status)
        {
            status = default;
            if (string.IsNullOrWhiteSpace(raw))
                return false;
            return AllowedStatuses.TryGetValue(raw.Trim(), out status);
        }

        // Mã hóa ngày, giờ bắt đầu và mã ca thành khóa phân trang dạng "yyyy-MM-dd|HH:mm:ss.fffffff|id" (Base64Url).
        private static string EncodeCursor(StaffShiftResponse item)
        {
            var payload = string.Create(
                CultureInfo.InvariantCulture,
                $"{item.ShiftDate:yyyy-MM-dd}|{item.StartTime:HH:mm:ss.fffffff}|{item.Id}");
            return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(payload));
        }

        // Giải mã cursor và kiểm tra ba phần: ngày, giờ bắt đầu và mã ca.
        private static bool TryDecodeCursor(string value, out StaffShiftCursor? cursor)
        {
            cursor = null;
            if (value.Length == 0 || value.Length > 256)
                return false;

            // 1. Giải mã Base64Url thành chuỗi và tách theo dấu '|'.
            string decoded;
            try
            {
                decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(value));
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException)
            {
                return false;
            }

            var parts = decoded.Split('|');
            if (parts.Length != 3)
                return false;

            // 2. Kiểm tra định dạng ngày, giờ bắt đầu và mã ca.
            if (!DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var shiftDate)
                || shiftDate == DateOnly.MinValue
                || shiftDate == DateOnly.MaxValue)
            {
                return false;
            }

            if (!TimeOnly.TryParseExact(parts[1], "HH:mm:ss.fffffff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var startTime))
                return false;

            if (!long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return false;

            // 3. Tạo cursor từ ba giá trị hợp lệ.
            cursor = new StaffShiftCursor(shiftDate, startTime, id);
            return true;
        }

        // Ánh xạ ca làm, thông tin nhân viên và các mốc làm việc sang phản hồi.
        // Tên nhân viên lấy từ tham số nếu có, nếu không thì từ Staff đã nạp kèm ca.
        private static StaffShiftResponse ToResponse(StaffShift shift, string? staffName = null) =>
            new(
                shift.Id,
                shift.StaffId,
                staffName ?? shift.Staff?.FullName ?? string.Empty,
                shift.ShiftDate,
                shift.StartTime,
                shift.EndTime,
                shift.StartedAt,
                shift.FinishedAt,
                shift.Status,
                shift.CreatedAt,
                shift.UpdatedAt);
    }
}
