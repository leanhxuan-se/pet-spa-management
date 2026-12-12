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
            if (currentUser.GetStaffId() is not { } staffId)
                return Result<IReadOnlyList<StaffShiftResponse>>.Forbidden("Chỉ tài khoản nhân viên mới có quyền xem ca làm của mình.");

            if (!PersonalDateWindow.TryRead(from, to, BusinessTime.Today, out var window, out var errors))
                return Result<IReadOnlyList<StaffShiftResponse>>.ValidationFailed(errors);

            var shifts = await staffShiftRepository.GetByStaffIdAsync(staffId, window, ct);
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
            if (!currentUser.CanManageStaff())
                return Result<PagedStaffShiftResponse>.Forbidden("Bạn không có quyền xem danh sách ca làm.");

            var errors = new Dictionary<string, string[]>();
            var effectivePageSize = pageSize ?? DefaultPageSize;
            StaffShiftStatus? parsedStatus = null;
            StaffShiftCursor? after = null;

            // Kiểm tra ngày, mã nhân viên, trạng thái, kích thước trang và cursor.
            if (date is { } day && (day == DateOnly.MinValue || day == DateOnly.MaxValue))
                errors["date"] = ["Ngày làm việc không hợp lệ."];

            if (staffId.HasValue && staffId.Value <= 0)
                errors["staffId"] = ["Mã nhân viên phải lớn hơn 0."];

            if (status is not null)
            {
                if (!TryParseShiftStatus(status, out var validStatus))
                    errors["status"] = ["Trạng thái ca làm không hợp lệ. Chỉ chấp nhận: SCHEDULED, WORKING, COMPLETED, CANCELLED."];
                else
                    parsedStatus = validStatus;
            }

            if (pageSize.HasValue && (pageSize.Value <= 0 || pageSize.Value > MaxPageSize))
                errors["pageSize"] = [$"Số bản ghi mỗi trang phải từ 1 đến {MaxPageSize}."];

            if (cursor is not null && !TryDecodeCursor(cursor, out after))
                errors["cursor"] = ["Cursor không hợp lệ."];

            if (errors.Count > 0)
                return Result<PagedStaffShiftResponse>.ValidationFailed(errors);

            var rows = await staffShiftRepository.GetPageAsync(
                date,
                staffId,
                parsedStatus,
                after,
                effectivePageSize + 1,
                ct);

            // Cắt số ca trả về và tạo cursor khi còn dữ liệu.
            var items = rows.Count > effectivePageSize
                ? rows.Take(effectivePageSize).ToArray()
                : rows;

            var nextCursor = rows.Count > effectivePageSize
                ? EncodeCursor(items[^1])
                : null;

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
            // Kiểm tra quyền quản lý và dữ liệu ca mới.
            if (!currentUser.CanManageStaff())
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền tạo ca làm.");

            if (request is null)
                return Result<StaffShiftResponse>.BadRequest("message", "Dữ liệu tạo ca làm không được để trống.");

            var errors = new Dictionary<string, string[]>();
            if (request.StaffId <= 0)
                errors["staffId"] = ["Mã nhân viên phải lớn hơn 0."];

            ValidateShiftDateAndTime(request.ShiftDate, request.StartTime, request.EndTime, errors);

            if (errors.Count > 0)
                return Result<StaffShiftResponse>.ValidationFailed(errors);

            // Chỉ lập ca cho nhân viên đang hoạt động.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var staffInfo = await staffShiftRepository.GetStaffInfoAsync(request.StaffId, ct);
            if (staffInfo is null)
                return Result<StaffShiftResponse>.NotFound("Không tìm thấy nhân viên.");

            if (staffInfo.Status != StaffStatus.ACTIVE)
                return Result<StaffShiftResponse>.UnActive("staffId", "Chỉ có thể tạo ca làm cho nhân viên đang hoạt động (ACTIVE).");

            // Chỉ nhân viên thực hiện dịch vụ (STAFF) mới có ca làm.
            if (staffInfo.Role != StaffRole.STAFF)
                return Result<StaffShiftResponse>.Conflict("staffId", "Chỉ nhân viên có vai trò STAFF mới được xếp ca làm.");

            // Kiểm tra ca mới không trùng với ca hiện có.
            var hasOverlap = await staffShiftRepository.HasOverlappingShiftAsync(
                request.StaffId,
                request.ShiftDate,
                request.StartTime,
                request.EndTime,
                excludeShiftId: null,
                ct);

            if (hasOverlap)
                return Result<StaffShiftResponse>.Conflict("Nhân viên đã có ca làm trùng khung giờ trong ngày này.");

            // Tạo ca đã lên lịch, ghi thời điểm tạo rồi lưu.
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
            if (request is null || (!request.HasSchedule && request.Status is null))
                return Task.FromResult(Result<StaffShiftResponse>.BadRequest("body", "Cần gửi ít nhất một trường cần sửa."));

            if (request.Status is not { } status)
                return UpdateAsync(id, request, currentUser, ct);

            if (request.HasSchedule)
                return Task.FromResult(Result<StaffShiftResponse>.BadRequest(
                    "status", "Không gửi status cùng ngày hoặc giờ ca; điều chỉnh lịch và chuyển trạng thái là hai yêu cầu riêng."));

            return status switch
            {
                StaffShiftStatus.WORKING => StartAsync(id, currentUser, ct),
                StaffShiftStatus.COMPLETED => FinishAsync(id, currentUser, ct),
                _ => Task.FromResult(Result<StaffShiftResponse>.BadRequest(
                    "status", "Trạng thái phải là WORKING (vào ca) hoặc COMPLETED (kết thúc ca); hủy ca dùng DELETE."))
            };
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
            // Kiểm tra quyền quản lý, mã ca và nội dung yêu cầu.
            if (!currentUser.CanManageStaff())
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền điều chỉnh ca làm.");

            if (id <= 0)
                return Result<StaffShiftResponse>.BadRequest("id", "Mã ca làm phải lớn hơn 0.");

            if (request is null)
                return Result<StaffShiftResponse>.BadRequest("message", "Dữ liệu điều chỉnh ca làm không được để trống.");

            // Đọc ca và kiểm tra ca vẫn ở trạng thái đã lên lịch.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var shift = await staffShiftRepository.GetByIdWithStaffAsync(id, ct);
            if (shift is null)
                return Result<StaffShiftResponse>.NotFound("Không tìm thấy ca làm.");

            // Ghép giá trị mới với lịch đang lưu.
            var shiftDate = request.ShiftDate ?? shift.ShiftDate;
            var startTime = request.StartTime ?? shift.StartTime;
            var endTime = request.EndTime ?? shift.EndTime;

            var errors = new Dictionary<string, string[]>();
            ValidateShiftDateAndTime(shiftDate, startTime, endTime, errors);
            if (errors.Count > 0)
                return Result<StaffShiftResponse>.ValidationFailed(errors);

            if (shift.Status != StaffShiftStatus.SCHEDULED)
            {
                var reason = shift.Status == StaffShiftStatus.WORKING
                    ? "Ca làm đang thực hiện (WORKING) không thể điều chỉnh để giữ nguyên mốc giờ bắt đầu thực tế."
                    : $"Chỉ có thể điều chỉnh ca làm ở trạng thái SCHEDULED (trạng thái hiện tại: {shift.Status}).";
                return Result<StaffShiftResponse>.Conflict(reason);
            }

            // Kiểm tra trùng ca, loại ca đang chỉnh sửa khỏi phép so sánh.
            var hasOverlap = await staffShiftRepository.HasOverlappingShiftAsync(
                shift.StaffId,
                shiftDate,
                startTime,
                endTime,
                excludeShiftId: shift.Id,
                ct);

            if (hasOverlap)
                return Result<StaffShiftResponse>.Conflict("Nhân viên đã có ca làm khác trùng khung giờ trong ngày này.");

            // Kiểm tra khung giờ mới vẫn bao phủ các phiên đã được giao trong ca cũ.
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

            // Áp dụng lịch mới và lưu thay đổi.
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
            // Kiểm tra quyền quản lý và mã ca cần hủy.
            if (!currentUser.CanManageStaff())
                return Result<bool>.Forbidden("Bạn không có quyền hủy ca làm.");

            if (id <= 0)
                return Result<bool>.BadRequest("id", "Mã ca làm phải lớn hơn 0.");

            // Đọc ca và kiểm tra trạng thái hiện tại.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var shift = await staffShiftRepository.GetByIdAsync(id, ct);
            if (shift is null)
                return Result<bool>.NotFound("Không tìm thấy ca làm.");

            if (shift.Status == StaffShiftStatus.CANCELLED)
                return Result<bool>.NoContent();

            if (shift.Status == StaffShiftStatus.WORKING)
                return Result<bool>.Conflict("Ca làm đang thực hiện (WORKING) không thể hủy; vui lòng kết thúc ca để giữ giờ thực tế.");

            if (shift.Status == StaffShiftStatus.COMPLETED)
                return Result<bool>.Conflict("Ca làm đã hoàn tất (COMPLETED), không thể hủy.");

            // Kiểm tra ca không còn phiên được phân công trong khung giờ.
            var shiftStartUtc = BusinessTime.ToUtc(shift.ShiftDate, shift.StartTime);
            var shiftEndUtc = BusinessTime.ToUtc(shift.ShiftDate, shift.EndTime);

            var hasActiveAssignments = await staffShiftRepository.HasActiveAssignedSessionsInWindowAsync(
                shift.StaffId,
                shiftStartUtc,
                shiftEndUtc,
                ct);

            if (hasActiveAssignments)
                return Result<bool>.Conflict("Ca vẫn còn phiên phân công, chưa thể hủy.");

            // Đánh dấu đã hủy và lưu thay đổi.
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
            // Kiểm tra tài khoản nhân viên và mã ca.
            if (!currentUser.HasStaffRole())
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền ghi nhận vào ca.");

            if (id <= 0)
                return Result<StaffShiftResponse>.BadRequest("id", "Mã ca làm phải lớn hơn 0.");

            // Đọc ca và kiểm tra người thao tác có quyền ghi nhận vào ca.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var shift = await staffShiftRepository.GetByIdWithStaffAsync(id, ct);
            if (shift is null)
                return Result<StaffShiftResponse>.NotFound("Không tìm thấy ca làm.");

            if (!currentUser.CanRecordStaffShift(shift.StaffId))
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền ghi nhận vào ca cho ca làm này.");

            // Chấp nhận yêu cầu lặp nếu đã vào ca, kiểm tra ca đang chờ bắt đầu ở lần đầu.
            if (shift.Status == StaffShiftStatus.WORKING)
                return Result<StaffShiftResponse>.Success(ToResponse(shift));

            if (shift.Status != StaffShiftStatus.SCHEDULED)
                return Result<StaffShiftResponse>.Conflict($"Không thể vào ca khi ca làm đang ở trạng thái {shift.Status}.");

            // Chuyển sang đang làm và lưu thời điểm vào ca.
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
            // Kiểm tra tài khoản nhân viên và mã ca.
            if (!currentUser.HasStaffRole())
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền ghi nhận kết thúc ca.");

            if (id <= 0)
                return Result<StaffShiftResponse>.BadRequest("id", "Mã ca làm phải lớn hơn 0.");

            // Đọc ca và kiểm tra quyền ghi nhận kết thúc.
            await using var transaction = await staffShiftRepository.BeginWriteAsync(ct);
            var shift = await staffShiftRepository.GetByIdWithStaffAsync(id, ct);
            if (shift is null)
                return Result<StaffShiftResponse>.NotFound("Không tìm thấy ca làm.");

            if (!currentUser.CanRecordStaffShift(shift.StaffId))
                return Result<StaffShiftResponse>.Forbidden("Bạn không có quyền ghi nhận kết thúc ca cho ca làm này.");

            // Xử lý yêu cầu lặp và kiểm tra ca đang làm.
            if (shift.Status == StaffShiftStatus.COMPLETED)
                return Result<StaffShiftResponse>.Success(ToResponse(shift));

            if (shift.Status != StaffShiftStatus.WORKING)
                return Result<StaffShiftResponse>.Conflict($"Chỉ có thể kết thúc ca đang ở trạng thái WORKING (trạng thái hiện tại: {shift.Status}).");

            // Chặn kết thúc nếu vẫn còn phiên đang thực hiện.
            var hasInProgressSessions = await staffShiftRepository.HasInProgressAssignedSessionsAsync(shift.StaffId, ct);
            if (hasInProgressSessions)
                return Result<StaffShiftResponse>.Conflict("Còn phiên dịch vụ đang làm, chưa thể kết thúc ca.");

            // Ghi thời điểm kết thúc từ lúc bắt đầu trở đi rồi lưu.
            var now = DateTime.UtcNow;
            var finishedAt = shift.StartedAt.HasValue && now < shift.StartedAt.Value
                ? shift.StartedAt.Value
                : now;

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
            return !string.IsNullOrWhiteSpace(raw) && AllowedStatuses.TryGetValue(raw.Trim(), out status);
        }

        // Mã hóa ngày, giờ bắt đầu và mã ca thành khóa phân trang.
        private static string EncodeCursor(StaffShiftResponse item)
        {
            var payload = string.Create(
                CultureInfo.InvariantCulture,
                $"{item.ShiftDate:yyyy-MM-dd}|{item.StartTime:HH:mm:ss.fffffff}|{item.Id}");
            return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(payload));
        }

        // Giải mã và kiểm tra ngày, giờ bắt đầu và mã ca trong cursor.
        private static bool TryDecodeCursor(string value, out StaffShiftCursor? cursor)
        {
            cursor = null;
            if (value.Length is 0 or > 256)
                return false;

            try
            {
                var decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(value));
                var parts = decoded.Split('|');
                if (parts.Length != 3)
                    return false;

                // Kiểm tra định dạng ngày, giờ bắt đầu và mã ca.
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

                // Tạo cursor từ ba giá trị hợp lệ.
                cursor = new StaffShiftCursor(shiftDate, startTime, id);
                return true;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException)
            {
                return false;
            }
        }

        // Ánh xạ ca làm, thông tin nhân viên và các mốc làm việc sang phản hồi.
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
