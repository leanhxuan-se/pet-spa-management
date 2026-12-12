// Xử lý tra cứu, tạo, cập nhật và chuyển trạng thái lịch hẹn.
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using PetSpa.Modules.Booking.Application.Abstractions;
using PetSpa.Modules.Booking.Application.Dtos;
using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Booking.Domain.Exceptions;
using PetSpa.Modules.Customer.Contracts;
using PetSpa.Modules.Customer.Contracts.Dtos;
using PetSpa.Modules.Resource.Contracts;
using BookingEntity = PetSpa.Modules.Booking.Domain.Entities.Booking;

namespace PetSpa.Modules.Booking.Application.Services;

public sealed class BookingService(
    IBookingRepository repository, ICustomerModule customers, IResourceModule resources)
{
    private static readonly TimeSpan PastBookingTolerance = TimeSpan.FromMinutes(5);

    // Đọc lịch hẹn theo mã và kiểm tra người gọi có quyền xem lịch.
    public async Task<BookingResult<BookingDto>> GetByIdAsync(long id, BookingActor actor, CancellationToken ct)
    {
        // Kiểm tra người gọi có tư cách đọc lịch hẹn.
        if (!actor.IsFrontDesk && actor.CustomerId is null)
            return BookingResult<BookingDto>.Forbidden();

        // Tra lịch theo mã và trả lỗi nếu không tìm thấy.
        var booking = await repository.GetByIdAsync(id, ct);
        if (booking is null)
            return BookingResult<BookingDto>.NotFound();

        // Kiểm tra quyền sở hữu trước khi trả chi tiết.
        return actor.CanAccess(booking.CustomerId)
            ? BookingResult<BookingDto>.Success(ToDto(booking))
            : BookingResult<BookingDto>.Forbidden();
    }

    // Lọc và phân trang lịch hẹn cho nhóm lễ tân và quản lý.
    public async Task<BookingResult<BookingPageDto>> GetPageAsync(
        BookingListQuery query, BookingActor actor, CancellationToken ct)
    {
        // Giới hạn tra cứu danh sách cho nhóm lễ tân và quản lý.
        if (!actor.IsFrontDesk)
            return BookingResult<BookingPageDto>.Forbidden();

        // Chuẩn hóa bộ lọc, kiểm tra kích thước trang và giải mã cursor.
        var errors = new Dictionary<string, string[]>();
        var limit = query.PageSize ?? 25;
        var suppliedPhone = query.ContactPhone?.Trim();
        // Giữ khả năng tìm theo giá trị cũ lưu trong lịch nếu số đó có định dạng khác.
        var phone = NormalizePhone(suppliedPhone) ?? suppliedPhone;
        BookingCursor? after = null;

        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            errors["status"] = ["Trạng thái booking không hợp lệ."];
        if (query.CustomerId <= 0)
            errors["customerId"] = ["Mã khách hàng phải lớn hơn 0."];
        if (query.Date is { } day && (day == DateOnly.MinValue || day == DateOnly.MaxValue))
            errors["date"] = ["Ngày hẹn không hợp lệ."];
        if (phone is { Length: 0 or > 30 })
            errors["contactPhone"] = ["Điện thoại liên hệ không hợp lệ."];
        if (limit is < 1 or > 100)
            errors["pageSize"] = ["Số lịch mỗi trang phải từ 1 đến 100."];
        if (query.Cursor is not null && !TryReadCursor(query.Cursor, out after))
            errors["cursor"] = ["Cursor không hợp lệ."];
        if (errors.Count > 0)
            return BookingResult<BookingPageDto>.Invalid(errors);

        // Đọc dư một dòng để xác định có trang tiếp theo hay không.
        var bookings = await repository.ReadPageAsync(query with { ContactPhone = phone }, after, limit + 1, ct);
        var items = bookings.Take(limit).Select(ToDto).ToArray();
        var next = bookings.Count > limit
            ? WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(
                new BookingCursor(StatusOrder(items[^1].Status), items[^1].BookingTime, items[^1].Id)))
            : null;
        return BookingResult<BookingPageDto>.Success(new(items, next));
    }

    // Tạo lịch hẹn kèm thông tin liên hệ và giá của các tùy chọn tại thời điểm đặt.
    public async Task<BookingResult<BookingDto>> CreateAsync(
        CreateBookingCommand command, BookingActor actor, CancellationToken ct)
    {
        // Kiểm tra quyền đặt lịch.
        if (!actor.IsFrontDesk)
            return BookingResult<BookingDto>.Forbidden();

        // Kiểm tra mã hồ sơ, thời điểm UTC và danh sách tùy chọn.
        var errors = new Dictionary<string, string[]>();
        if (command.CustomerId <= 0)
            errors["customerId"] = ["Mã khách hàng phải lớn hơn 0."];
        if (command.PetId <= 0)
            errors["petId"] = ["Mã thú cưng phải lớn hơn 0."];
        ValidateUtc(command.BookingTime, errors);
        ValidateNotPast(command.BookingTime, errors);
        ValidateServices(command.ServiceOptionIds, errors);
        if (errors.Count > 0)
            return BookingResult<BookingDto>.Invalid(errors);

        // Đối chiếu chủ nuôi, thú cưng và tùy chọn còn hoạt động.
        var customer = await customers.GetBookingCustomerAsync(command.CustomerId, command.PetId, ct);
        if (customer is null)
            errors["petId"] = ["Thú cưng phải thuộc đúng khách hàng và cả hai hồ sơ phải ACTIVE."];

        var options = await GetOptionsAsync(command.ServiceOptionIds!, errors, ct);
        if (customer is not null)
            ValidatePetFit(customer, options.Values, errors);
        if (errors.Count > 0)
            return BookingResult<BookingDto>.Invalid(errors);

        // Tạo lịch và lưu giá hiện hành cho từng tùy chọn.
        var now = BookingEntity.UtcNow();
        var booking = new BookingEntity
        {
            CustomerId = command.CustomerId,
            PetId = command.PetId,
            BookingTime = BookingEntity.AtDatabasePrecision(command.BookingTime),
            ContactName = customer!.FullName,
            ContactPhone = customer.Phone,
            Note = command.Note,
            CreatedAt = now,
            UpdatedAt = now,
            BookingDetails = command.ServiceOptionIds!.Select(id => new BookingDetail
            {
                ServiceOptionsId = id,
                UnitPrice = options[id].UnitPrice
            }).ToList()
        };
        // Lưu lịch cùng các dòng dịch vụ.
        repository.Add(booking);
        await repository.SaveChangesAsync(ct);
        return BookingResult<BookingDto>.Success(ToDto(booking));
    }

    // PATCH: cập nhật thông tin lịch, thay dịch vụ và chuyển trạng thái trong cùng một giao dịch dưới khóa lịch.
    // Mỗi phần chỉ chạy khi body có trường tương ứng; một phần thất bại thì không lưu phần nào.
    public async Task<BookingResult<BookingDto>> UpdateAsync(
        long id, UpdateBookingCommand command, BookingActor actor, CancellationToken ct)
    {
        if (!actor.IsFrontDesk)
            return BookingResult<BookingDto>.Forbidden();

        // Kiểm tra body có trường cần sửa và trạng thái đích hợp lệ trước khi khóa lịch.
        var targetStatus = UpdateBookingCommand.ParseStatus(command.Status);
        var errors = new Dictionary<string, string[]>();
        if (!command.HasDetails && !command.HasServiceOptionIds && !command.HasStatus)
            errors["body"] = ["Cần gửi ít nhất một trường cần sửa."];
        if (command.HasStatus && targetStatus is null)
            errors["status"] = ["Trạng thái phải là confirmed hoặc completed."];
        if (command.HasServiceOptionIds)
            ValidateServices(command.ServiceOptionIds, errors);
        if (errors.Count > 0)
            return BookingResult<BookingDto>.Invalid(errors);

        try
        {
            return await UpdateLockedAsync(id, actor, async (booking, token) =>
            {
                var changed = false;
                if (command.HasDetails)
                {
                    if (await ApplyDetailsAsync(booking, command, token) is { } failure)
                        return failure;
                    changed = true;
                }
                if (command.HasServiceOptionIds)
                {
                    if (await ApplyServicesAsync(booking, command.ServiceOptionIds!, token) is { } failure)
                        return failure;
                    changed = true;
                }
                if (targetStatus is { } status && booking.Status != status)
                {
                    if (await ApplyStatusAsync(booking, status, token) is { } failure)
                        return failure;
                    changed = true;
                }

                // Yêu cầu chỉ lặp lại trạng thái hiện tại thì trả lịch mà không ghi.
                return changed
                    ? await SaveAsync(booking, BookingEntity.UtcNow(), token)
                    : BookingResult<BookingDto>.Success(ToDto(booking));
            }, ct);
        }
        catch (BookingDetailInUseException exception)
        {
            return BookingResult<BookingDto>.Conflict(exception.Message);
        }
    }

    // Sửa giờ hẹn, liên hệ và ghi chú; chỉ cho lịch PENDING.
    private async Task<BookingResult<BookingDto>?> ApplyDetailsAsync(
        BookingEntity booking, UpdateBookingCommand command, CancellationToken ct)
    {
        if (booking.Status != BookingStatus.PENDING || booking.LegacyHandoffNeedsReview)
            return BookingResult<BookingDto>.Conflict("Chỉ được sửa thông tin lịch PENDING trước bàn giao.");

        // Chuẩn hóa và kiểm tra từng trường mà yêu cầu có gửi.
        var errors = new Dictionary<string, string[]>();
        var contactName = command.ContactName?.Trim();
        var contactPhone = NormalizePhone(command.ContactPhone);
        if (command.HasBookingTime)
        {
            ValidateUtc(command.BookingTime, errors);
            ValidateNotPast(command.BookingTime, errors);
        }
        if (command.HasContactName && (string.IsNullOrWhiteSpace(contactName) || contactName.Length > 150))
            errors["contactName"] = ["Tên liên hệ phải có từ 1 đến 150 ký tự."];
        if (command.HasContactPhone && contactPhone is null)
            errors["contactPhone"] = ["Điện thoại liên hệ không hợp lệ."];
        if (errors.Count > 0)
            return BookingResult<BookingDto>.Invalid(errors);

        // Áp dụng các thay đổi được gửi.
        if (command.HasBookingTime)
            booking.BookingTime = BookingEntity.AtDatabasePrecision(command.BookingTime!.Value);
        if (command.HasContactName)
            booking.ContactName = contactName;
        if (command.HasContactPhone)
            booking.ContactPhone = contactPhone;
        if (command.HasNote)
            booking.Note = command.Note;
        // Bổ sung thông tin liên hệ còn thiếu trước khi lưu.
        if (booking.ContactName is null || booking.ContactPhone is null)
        {
            var contact = await customers.GetBookingContactAsync(booking.CustomerId, ct);
            booking.ContactName ??= contact?.FullName;
            booking.ContactPhone ??= contact?.Phone;
        }
        return null;
    }

    // Thay tập tùy chọn trước bàn giao; giữ giá của các dòng còn lại, dòng mới lấy giá hiện hành.
    private async Task<BookingResult<BookingDto>?> ApplyServicesAsync(
        BookingEntity booking, IReadOnlyList<long> serviceOptionIds, CancellationToken ct)
    {
        if (booking.Status is not (BookingStatus.PENDING or BookingStatus.CONFIRMED)
            || booking.SessionsCreatedAt.HasValue || booking.LegacyHandoffNeedsReview)
            return BookingResult<BookingDto>.Conflict("Chỉ được đổi dịch vụ cho lịch PENDING hoặc CONFIRMED trước bàn giao.");

        // Xác định các dòng cần bỏ; không được bỏ dòng đã thực hiện.
        var selectedIds = serviceOptionIds.ToHashSet();
        var removed = booking.BookingDetails.Where(d => !selectedIds.Contains(d.ServiceOptionsId)).ToArray();
        if (removed.Any(d => d.Status is BookingDetailStatus.WORKING or BookingDetailStatus.COMPLETED))
            return BookingResult<BookingDto>.Conflict("Không thể bỏ dịch vụ đang thực hiện hoặc đã hoàn thành.");

        // Đối chiếu tùy chọn với danh mục hiện tại và với loài, cân nặng của thú cưng.
        var errors = new Dictionary<string, string[]>();
        var options = await GetOptionsAsync(serviceOptionIds, errors, ct);
        var addedOptions = options.Values.Where(o => booking.BookingDetails.All(d => d.ServiceOptionsId != o.Id)).ToArray();
        if (addedOptions.Length > 0 &&
            await customers.GetBookingCustomerAsync(booking.CustomerId, booking.PetId, ct) is { } pet)
            ValidatePetFit(pet, addedOptions, errors);
        if (errors.Count > 0)
            return BookingResult<BookingDto>.Invalid(errors);

        // Loại dòng đã bỏ và thêm dòng mới.
        foreach (var detail in removed)
        {
            repository.RemoveDetail(detail);
            booking.BookingDetails.Remove(detail);
        }
        var retainedIds = booking.BookingDetails.Select(d => d.ServiceOptionsId).ToHashSet();
        foreach (var optionId in serviceOptionIds.Where(optionId => !retainedIds.Contains(optionId)))
        {
            booking.BookingDetails.Add(new BookingDetail
            {
                ServiceOptionsId = optionId,
                UnitPrice = options[optionId].UnitPrice
            });
        }
        return null;
    }

    // Tiếp nhận (PENDING -> CONFIRMED) hoặc chốt lịch (CONFIRMED -> COMPLETED) khi đủ điều kiện.
    private async Task<BookingResult<BookingDto>?> ApplyStatusAsync(
        BookingEntity booking, BookingStatus target, CancellationToken ct)
    {
        if (booking.LegacyHandoffNeedsReview)
            return BookingResult<BookingDto>.Conflict("Cần đối soát tập dịch vụ của lịch trước khi chuyển trạng thái.");

        if (target == BookingStatus.CONFIRMED)
        {
            if (booking.Status != BookingStatus.PENDING
                || booking.BookingDetails.Count == 0
                || booking.BookingDetails.Any(d => d.Status != BookingDetailStatus.ASSIGNED))
                return BookingResult<BookingDto>.Conflict("Chỉ được tiếp nhận lịch PENDING có dịch vụ hợp lệ.");

            var optionIds = booking.BookingDetails.Select(d => d.ServiceOptionsId).Distinct().ToArray();
            var options = await resources.GetActiveServiceOptionsAsync(optionIds, ct);
            if (optionIds.Length != booking.BookingDetails.Count || options.Count != optionIds.Length)
                return BookingResult<BookingDto>.Conflict("Lịch có tùy chọn dịch vụ không còn hợp lệ.");

            booking.CheckIn ??= BookingEntity.UtcNow();
        }
        else if (booking.Status != BookingStatus.CONFIRMED || !booking.HasCompleteHandoff()
            || booking.BookingDetails.Any(d => d.Status is not (BookingDetailStatus.COMPLETED or BookingDetailStatus.CANCELLED))
            || booking.BookingDetails.All(d => d.Status != BookingDetailStatus.COMPLETED))
        {
            return BookingResult<BookingDto>.Conflict("Cần đủ dòng đã kết thúc và ít nhất một dòng COMPLETED để chốt lịch.");
        }

        booking.Status = target;
        return null;
    }

    // Hủy lịch hẹn và các dòng dịch vụ khi đủ điều kiện.
    public Task<BookingResult<BookingDto>> CancelAsync(long id, BookingActor actor, CancellationToken ct)
        => UpdateLockedAsync(id, actor, async (booking, token) =>
        {
            // Trả lại kết quả hiện tại nếu lịch đã hủy.
            if (booking.Status == BookingStatus.CANCELLED)
                return BookingResult<BookingDto>.Success(ToDto(booking));
            // Kiểm tra trạng thái lịch, dấu bàn giao và tiến độ dịch vụ.
            if (booking.Status is not (BookingStatus.PENDING or BookingStatus.CONFIRMED)
                || booking.LegacyHandoffNeedsReview)
                return BookingResult<BookingDto>.Conflict("Lịch không đủ điều kiện hủy.");
            if (booking.SessionsCreatedAt.HasValue && (booking.Status != BookingStatus.CONFIRMED
                || !booking.HasCompleteHandoff() || booking.BookingDetails.Any(d => d.Status != BookingDetailStatus.CANCELLED)))
                return BookingResult<BookingDto>.Conflict("Chỉ được hủy sau bàn giao khi đủ dòng và mọi dòng đã hủy.");
            if (!booking.SessionsCreatedAt.HasValue
                && booking.BookingDetails.Any(d => d.Status is BookingDetailStatus.WORKING or BookingDetailStatus.COMPLETED))
                return BookingResult<BookingDto>.Conflict("Lịch có dòng đã thực hiện và cần đối soát phiên.");

            // Đánh dấu hủy lịch và các chi tiết rồi lưu thời điểm hủy.
            foreach (var detail in booking.BookingDetails)
                detail.Status = BookingDetailStatus.CANCELLED;
            booking.Status = BookingStatus.CANCELLED;
            var now = BookingEntity.UtcNow();
            booking.CancelledAt ??= now;
            booking.CancelledByAccountId ??= actor.AccountId;
            return await SaveAsync(booking, now, token);
        }, ct);

    // Kiểm tra quyền rồi cập nhật lịch hẹn dưới khóa trong một giao dịch.
    private Task<BookingResult<BookingDto>> UpdateLockedAsync(
        long id, BookingActor actor, Func<BookingEntity, CancellationToken, Task<BookingResult<BookingDto>>> update,
        CancellationToken ct)
    {
        if (!actor.IsFrontDesk)
            return Task.FromResult(BookingResult<BookingDto>.Forbidden());

        return repository.InTransactionAsync(async token =>
        {
            var booking = await repository.GetForUpdateAsync(id, token);
            return booking is null ? BookingResult<BookingDto>.NotFound() : await update(booking, token);
        }, ct);
    }

    // Cập nhật thời điểm sửa, lưu lịch hẹn và trả DTO.
    private async Task<BookingResult<BookingDto>> SaveAsync(BookingEntity booking, DateTime now, CancellationToken ct)
    {
        booking.UpdatedAt = now;
        await repository.SaveChangesAsync(ct);
        return BookingResult<BookingDto>.Success(ToDto(booking));
    }

    // Tra tùy chọn đang hoạt động và ghi lỗi cho các mã không dùng được.
    private async Task<Dictionary<long, BookableServiceOption>> GetOptionsAsync(
        IReadOnlyList<long> ids, Dictionary<string, string[]> errors, CancellationToken ct)
    {
        // Tra các tùy chọn còn hoạt động và tra nhanh theo mã.
        var options = (await resources.GetActiveServiceOptionsAsync(ids, ct)).ToDictionary(o => o.Id);
        // Ghi lỗi cho các mã không nhận đặt lịch.
        var unavailable = ids.Where(id => !options.ContainsKey(id)).ToArray();
        if (unavailable.Length > 0)
            errors["serviceOptionIds"] = [$"Tùy chọn không tồn tại hoặc option/service/category không ACTIVE: {string.Join(", ", unavailable)}."];
        return options;
    }

    // Ghi lỗi khi thời điểm hẹn thiếu, không ở UTC hoặc nằm ngoài phạm vi hỗ trợ.
    private static void ValidateUtc(DateTime? value, Dictionary<string, string[]> errors)
    {
        if (value is not { Kind: DateTimeKind.Utc } time || time == DateTime.MinValue || time == DateTime.MaxValue)
            errors["bookingTime"] = ["Giờ hẹn phải hợp lệ và ở UTC (hậu tố Z)."];
    }

    // Giờ hẹn không được ở quá khứ; cho phép lệch đồng hồ nhỏ khi quầy đặt lịch cho khách đang có mặt.
    private static void ValidateNotPast(DateTime? value, Dictionary<string, string[]> errors)
    {
        if (!errors.ContainsKey("bookingTime") && value is { } time && time < DateTime.UtcNow - PastBookingTolerance)
            errors["bookingTime"] = ["Giờ hẹn không được ở quá khứ."];
    }

    // BR-RES-05: tùy chọn phải đúng loài của thú cưng; nếu đã biết cân nặng thì phải nằm trong khoảng của tùy chọn.
    // Thú cưng chưa có cân nặng vẫn đặt được, quầy cân và chọn lại tùy chọn khi tiếp nhận.
    private static void ValidatePetFit(
        BookingCustomerDto pet, IEnumerable<BookableServiceOption> options, Dictionary<string, string[]> errors)
    {
        var mismatched = options
            .Where(option =>
                (option.Species is { } species && !string.Equals(species, pet.Species, StringComparison.OrdinalIgnoreCase)) ||
                (pet.WeightKg is { } weight && (weight < option.MinWeight || weight > option.MaxWeight)))
            .Select(option => option.Id)
            .ToArray();
        if (mismatched.Length > 0)
            errors["serviceOptionIds"] =
                [$"Tùy chọn không phù hợp loài hoặc cân nặng của thú cưng: {string.Join(", ", mismatched)}."];
    }

    // Kiểm tra danh sách mã tùy chọn có phần tử, hợp lệ và không trùng.
    private static void ValidateServices(IReadOnlyList<long>? ids, Dictionary<string, string[]> errors)
    {
        if (ids is null || ids.Count == 0)
            errors["serviceOptionIds"] = ["Cần ít nhất một tùy chọn dịch vụ."];
        else if (ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Count)
            errors["serviceOptionIds"] = ["ID tùy chọn phải lớn hơn 0 và không được trùng."];
    }

    // Kiểm tra số liên hệ và chuyển đầu số di động Việt Nam phù hợp về dạng nội địa.
    private static string? NormalizePhone(string? value)
    {
        // Loại khoảng trắng và kiểm tra số lượng chữ số.
        var phone = value?.Trim();
        if (string.IsNullOrEmpty(phone))
            return null;
        var digits = phone[0] == '+' ? phone[1..] : phone;
        if (digits.Length is < 7 or > 15 || !digits.All(char.IsAsciiDigit))
            return null;
        // Đổi đầu số quốc tế của di động Việt Nam phù hợp về dạng nội địa.
        return phone is ['+', '8', '4', '3' or '5' or '7' or '8' or '9', ..] && phone.Length == 12
            ? "0" + phone[3..] : phone;
    }

    // Chuyển trạng thái lịch hẹn thành thứ tự dùng khi phân trang.
    private static int StatusOrder(BookingStatus status) => status switch
    {
        BookingStatus.COMPLETED => 0,
        BookingStatus.CONFIRMED => 1,
        BookingStatus.PAID => 2,
        BookingStatus.PENDING => 3,
        BookingStatus.CANCELLED => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    // Giải mã và kiểm tra khóa phân trang của lịch hẹn.
    private static bool TryReadCursor(string value, out BookingCursor? cursor)
    {
        cursor = null;
        if (value.Length is 0 or > 256)
            return false;
        try
        {
            cursor = JsonSerializer.Deserialize<BookingCursor>(WebEncoders.Base64UrlDecode(value));
            return cursor is { StatusOrder: >= 0 and <= 4, Id: > 0 }
                && (cursor.BookingTime is null or { Kind: DateTimeKind.Utc });
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return false;
        }
    }

    // Chuyển lịch hẹn cùng các chi tiết và giá đã lưu sang DTO.
    private static BookingDto ToDto(BookingEntity booking)
        => new(booking.Id, booking.CustomerId, booking.PetId, booking.BookingTime,
            booking.CheckIn, booking.CheckOut, booking.Note, booking.Status, booking.CreatedAt, booking.UpdatedAt,
            booking.BookingDetails.OrderBy(d => d.Id).Select(d => new BookingDetailDto(
                d.Id, d.ServiceOptionsId, d.UnitPrice, d.Status)).ToArray(),
            booking.ContactName, booking.ContactPhone, booking.SessionsCreatedAt, booking.CancelledAt);
}
