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
using PetSpa.SharedKernel.Application.Abstractions;
using BookingEntity = PetSpa.Modules.Booking.Domain.Entities.Booking;

namespace PetSpa.Modules.Booking.Application.Services;

internal sealed class BookingService(
    IBookingRepository repository, ICustomerModule customers, IResourceModule resources)
{
    private const string BookingNotFound = "Không tìm thấy booking.";
    private const string NotAllowed = "Bạn không có quyền thực hiện thao tác này.";

    // Cho phép giờ hẹn sớm hơn hiện tại tối đa 5 phút (đồng hồ máy quầy có thể lệch một chút).
    private static readonly TimeSpan PastBookingTolerance = TimeSpan.FromMinutes(5);

    // Đọc lịch hẹn theo mã và kiểm tra người gọi có quyền xem lịch.
    public async Task<Result<BookingDto>> GetByIdAsync(long id, BookingActor actor, CancellationToken ct)
    {
        // 1. Chỉ quầy (lễ tân, quản lý) hoặc khách hàng mới được đọc lịch hẹn.
        if (!actor.IsFrontDesk && actor.CustomerId is null)
            return Result<BookingDto>.Forbidden(NotAllowed);

        // 2. Tra lịch theo mã.
        var booking = await repository.GetByIdAsync(id, ct);
        if (booking is null)
            return Result<BookingDto>.NotFound(BookingNotFound);

        // 3. Khách hàng chỉ được xem lịch của chính mình.
        if (!actor.CanAccess(booking.CustomerId))
            return Result<BookingDto>.Forbidden(NotAllowed);

        return Result<BookingDto>.Success(ToDto(booking));
    }

    // Lọc và phân trang lịch hẹn cho nhóm lễ tân và quản lý.
    public async Task<Result<BookingPageDto>> GetPageAsync(
        BookingListQuery query, BookingActor actor, CancellationToken ct)
    {
        // 1. Chỉ quầy mới được tra danh sách lịch hẹn.
        if (!actor.IsFrontDesk)
            return Result<BookingPageDto>.Forbidden(NotAllowed);

        // 2. Chuẩn hóa số điện thoại cần tìm. Nếu số không chuẩn hóa được thì vẫn tìm theo đúng chuỗi đã gửi,
        //    vì lịch cũ có thể đang lưu số ở định dạng khác.
        var suppliedPhone = query.ContactPhone?.Trim();
        var phone = NormalizePhone(suppliedPhone) ?? suppliedPhone;
        var limit = query.PageSize ?? 25;

        // 3. Kiểm tra từng bộ lọc và giải mã cursor của trang trước.
        var errors = new Dictionary<string, string[]>();
        BookingCursor? after = null;
        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            errors["status"] = ["Trạng thái booking không hợp lệ."];
        if (query.CustomerId <= 0)
            errors["customerId"] = ["Mã khách hàng phải lớn hơn 0."];
        if (query.Date.HasValue && (query.Date.Value == DateOnly.MinValue || query.Date.Value == DateOnly.MaxValue))
            errors["date"] = ["Ngày hẹn không hợp lệ."];
        if (phone is not null && (phone.Length == 0 || phone.Length > 30))
            errors["contactPhone"] = ["Điện thoại liên hệ không hợp lệ."];
        if (limit < 1 || limit > 100)
            errors["pageSize"] = ["Số lịch mỗi trang phải từ 1 đến 100."];
        if (query.Cursor is not null && !TryReadCursor(query.Cursor, out after))
            errors["cursor"] = ["Cursor không hợp lệ."];
        if (errors.Count > 0)
            return Result<BookingPageDto>.ValidationFailed(errors);

        // 4. Đọc dư một dòng (limit + 1) để biết còn trang tiếp theo hay không.
        var bookings = await repository.ReadPageAsync(query with { ContactPhone = phone }, after, limit + 1, ct);
        var items = bookings.Take(limit).Select(ToDto).ToArray();

        // 5. Còn trang sau thì mã hóa dòng cuối của trang này thành cursor.
        string? next = null;
        if (bookings.Count > limit)
        {
            var last = items[^1];
            var cursor = new BookingCursor(StatusOrder(last.Status), last.BookingTime, last.Id);
            next = WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(cursor));
        }

        return Result<BookingPageDto>.Success(new(items, next));
    }

    // Tạo lịch hẹn kèm thông tin liên hệ và giá của các tùy chọn tại thời điểm đặt.
    public async Task<Result<BookingDto>> CreateAsync(
        CreateBookingCommand command, BookingActor actor, CancellationToken ct)
    {
        // 1. Chỉ quầy mới được đặt lịch.
        if (!actor.IsFrontDesk)
            return Result<BookingDto>.Forbidden(NotAllowed);

        // 2. Kiểm tra mã hồ sơ, giờ hẹn (UTC, không ở quá khứ) và danh sách tùy chọn.
        var errors = new Dictionary<string, string[]>();
        if (command.CustomerId <= 0)
            errors["customerId"] = ["Mã khách hàng phải lớn hơn 0."];
        if (command.PetId <= 0)
            errors["petId"] = ["Mã thú cưng phải lớn hơn 0."];
        ValidateUtc(command.BookingTime, errors);
        ValidateNotPast(command.BookingTime, errors);
        ValidateServices(command.ServiceOptionIds, errors);
        if (errors.Count > 0)
            return Result<BookingDto>.ValidationFailed(errors);

        // 3. Hỏi module Customer: thú cưng phải thuộc đúng khách và cả hai còn ACTIVE.
        var customer = await customers.GetBookingCustomerAsync(command.CustomerId, command.PetId, ct);
        if (customer is null)
            errors["petId"] = ["Thú cưng phải thuộc đúng khách hàng và cả hai hồ sơ phải ACTIVE."];

        // 4. Hỏi module Resource: các tùy chọn còn nhận đặt và hợp với loài, cân nặng của thú cưng.
        var serviceOptionIds = command.ServiceOptionIds!;
        var options = await GetOptionsAsync(serviceOptionIds, errors, ct);
        if (customer is not null)
            ValidatePetFit(customer, options.Values, errors);
        if (errors.Count > 0)
            return Result<BookingDto>.ValidationFailed(errors);

        // 5. Tạo lịch; mỗi dòng dịch vụ lưu lại đơn giá hiện hành để sau này giá đổi cũng không ảnh hưởng lịch đã đặt.
        var details = new List<BookingDetail>();
        foreach (var optionId in serviceOptionIds)
        {
            details.Add(new BookingDetail
            {
                ServiceOptionsId = optionId,
                UnitPrice = options[optionId].UnitPrice
            });
        }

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
            BookingDetails = details
        };

        // 6. Lưu lịch cùng các dòng dịch vụ.
        repository.Add(booking);
        await repository.SaveChangesAsync(ct);
        return Result<BookingDto>.Success(ToDto(booking));
    }

    // PATCH: cập nhật thông tin lịch, thay dịch vụ và chuyển trạng thái trong cùng một giao dịch.
    // Mỗi phần chỉ chạy khi body có trường tương ứng; một phần thất bại thì không lưu phần nào.
    public async Task<Result<BookingDto>> UpdateAsync(
        long id, UpdateBookingCommand command, BookingActor actor, CancellationToken ct)
    {
        // 1. Chỉ quầy mới được sửa lịch.
        if (!actor.IsFrontDesk)
            return Result<BookingDto>.Forbidden(NotAllowed);

        // 2. Kiểm tra body trước khi mở giao dịch: có trường cần sửa và trạng thái đích hợp lệ.
        var targetStatus = UpdateBookingCommand.ParseStatus(command.Status);
        var errors = new Dictionary<string, string[]>();
        if (!command.HasDetails && !command.HasServiceOptionIds && !command.HasStatus)
            errors["body"] = ["Cần gửi ít nhất một trường cần sửa."];
        if (command.HasStatus && targetStatus is null)
            errors["status"] = ["Trạng thái phải là confirmed hoặc completed."];
        if (command.HasServiceOptionIds)
            ValidateServices(command.ServiceOptionIds, errors);
        if (errors.Count > 0)
            return Result<BookingDto>.ValidationFailed(errors);

        try
        {
            // 3. Trong giao dịch: đọc lịch rồi áp dụng lần lượt từng phần được gửi.
            return await UpdateInTransactionAsync(id, actor, async (booking, token) =>
            {
                var changed = false;

                // 3a. Sửa giờ hẹn, liên hệ, ghi chú.
                if (command.HasDetails)
                {
                    var failure = await ApplyDetailsAsync(booking, command, token);
                    if (failure is not null)
                        return failure;
                    changed = true;
                }

                // 3b. Thay danh sách dịch vụ.
                if (command.HasServiceOptionIds)
                {
                    var failure = await ApplyServicesAsync(booking, command.ServiceOptionIds!, token);
                    if (failure is not null)
                        return failure;
                    changed = true;
                }

                // 3c. Chuyển trạng thái (bỏ qua nếu lịch đã ở đúng trạng thái đó).
                if (targetStatus.HasValue && booking.Status != targetStatus.Value)
                {
                    var failure = await ApplyStatusAsync(booking, targetStatus.Value, token);
                    if (failure is not null)
                        return failure;
                    changed = true;
                }

                // 4. Có thay đổi thì lưu; yêu cầu chỉ lặp lại trạng thái hiện tại thì trả lịch mà không ghi.
                if (!changed)
                    return Result<BookingDto>.Success(ToDto(booking));
                return await SaveAsync(booking, BookingEntity.UtcNow(), token);
            }, ct);
        }
        catch (BookingDetailInUseException exception)
        {
            // Dòng dịch vụ bị bỏ đang được phiên hoặc hóa đơn tham chiếu nên DB từ chối xóa.
            return Result<BookingDto>.Conflict(exception.Message);
        }
    }

    // Sửa giờ hẹn, liên hệ và ghi chú; chỉ cho lịch PENDING. Trả null khi thành công, trả lỗi khi thất bại.
    private async Task<Result<BookingDto>?> ApplyDetailsAsync(
        BookingEntity booking, UpdateBookingCommand command, CancellationToken ct)
    {
        // 1. Chỉ lịch PENDING (chưa check-in) mới được sửa thông tin.
        if (booking.Status != BookingStatus.PENDING)
            return Result<BookingDto>.Conflict("Chỉ được sửa thông tin lịch PENDING trước bàn giao.");

        // 2. Chuẩn hóa và kiểm tra từng trường mà yêu cầu có gửi.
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
            return Result<BookingDto>.ValidationFailed(errors);

        // 3. Áp dụng các trường được gửi; trường không gửi giữ nguyên.
        if (command.HasBookingTime)
            booking.BookingTime = BookingEntity.AtDatabasePrecision(command.BookingTime!.Value);
        if (command.HasContactName)
            booking.ContactName = contactName;
        if (command.HasContactPhone)
            booking.ContactPhone = contactPhone;
        if (command.HasNote)
            booking.Note = command.Note;

        // 4. Client gửi null để xóa liên hệ thì lấy lại tên và số từ hồ sơ khách.
        if (booking.ContactName is null || booking.ContactPhone is null)
        {
            var contact = await customers.GetBookingContactAsync(booking.CustomerId, ct);
            booking.ContactName ??= contact?.FullName;
            booking.ContactPhone ??= contact?.Phone;
        }
        return null;
    }

    // Thay tập tùy chọn trước bàn giao; giữ giá của các dòng còn lại, dòng mới lấy giá hiện hành.
    // D-24: sau check-in (CONFIRMED) chỉ được thêm dịch vụ, không được bỏ dịch vụ đã nhận.
    private async Task<Result<BookingDto>?> ApplyServicesAsync(
        BookingEntity booking, IReadOnlyList<long> serviceOptionIds, CancellationToken ct)
    {
        // 1. Chỉ lịch PENDING hoặc CONFIRMED chưa bàn giao mới được đổi dịch vụ.
        var canChangeServices = booking.Status == BookingStatus.PENDING || booking.Status == BookingStatus.CONFIRMED;
        if (!canChangeServices || booking.SessionsCreatedAt.HasValue)
            return Result<BookingDto>.Conflict("Chỉ được đổi dịch vụ cho lịch PENDING hoặc CONFIRMED trước bàn giao.");

        // 2. Tìm các dòng hiện có nhưng không còn trong danh sách mới (dòng bị bỏ).
        var selectedIds = serviceOptionIds.ToHashSet();
        var removed = booking.BookingDetails.Where(d => !selectedIds.Contains(d.ServiceOptionsId)).ToArray();

        // 3. Lịch đã check-in không được bỏ dòng nào.
        if (removed.Length > 0 && booking.Status == BookingStatus.CONFIRMED)
            return Result<BookingDto>.Conflict(
                "Lịch đã check-in không được hủy dịch vụ; chỉ được thêm dịch vụ. Dịch vụ không thực hiện được thì báo sự cố trên phiên.");

        // 4. Kiểm tra tùy chọn còn nhận đặt; dòng mới thêm phải hợp với loài, cân nặng của thú cưng.
        var errors = new Dictionary<string, string[]>();
        var options = await GetOptionsAsync(serviceOptionIds, errors, ct);
        var currentIds = booking.BookingDetails.Select(d => d.ServiceOptionsId).ToHashSet();
        var addedOptions = options.Values.Where(o => !currentIds.Contains(o.Id)).ToArray();
        if (addedOptions.Length > 0)
        {
            var pet = await customers.GetBookingCustomerAsync(booking.CustomerId, booking.PetId, ct);
            if (pet is not null)
                ValidatePetFit(pet, addedOptions, errors);
        }
        if (errors.Count > 0)
            return Result<BookingDto>.ValidationFailed(errors);

        // 5. Xóa các dòng bị bỏ.
        foreach (var detail in removed)
        {
            repository.RemoveDetail(detail);
            booking.BookingDetails.Remove(detail);
        }

        // 6. Thêm dòng cho các tùy chọn chưa có, lấy đơn giá hiện hành.
        var retainedIds = booking.BookingDetails.Select(d => d.ServiceOptionsId).ToHashSet();
        foreach (var optionId in serviceOptionIds)
        {
            if (retainedIds.Contains(optionId))
                continue;

            booking.BookingDetails.Add(new BookingDetail
            {
                ServiceOptionsId = optionId,
                UnitPrice = options[optionId].UnitPrice
            });
        }
        return null;
    }

    // Tiếp nhận (PENDING -> CONFIRMED) hoặc chốt lịch (CONFIRMED -> COMPLETED) khi đủ điều kiện.
    private async Task<Result<BookingDto>?> ApplyStatusAsync(
        BookingEntity booking, BookingStatus target, CancellationToken ct)
    {
        if (target == BookingStatus.CONFIRMED)
        {
            // Tiếp nhận (check-in).
            // 1. Lịch phải PENDING, có dịch vụ và mọi dòng đều đang chờ thực hiện (ASSIGNED).
            var allAssigned = booking.BookingDetails.All(d => d.Status == BookingDetailStatus.ASSIGNED);
            if (booking.Status != BookingStatus.PENDING || booking.BookingDetails.Count == 0 || !allAssigned)
                return Result<BookingDto>.Conflict("Chỉ được tiếp nhận lịch PENDING có dịch vụ hợp lệ.");

            // 2. Mỗi tùy chọn chỉ xuất hiện một lần và vẫn còn nhận đặt ở thời điểm tiếp nhận.
            var optionIds = booking.BookingDetails.Select(d => d.ServiceOptionsId).Distinct().ToArray();
            var options = await resources.GetActiveServiceOptionsAsync(optionIds, ct);
            if (optionIds.Length != booking.BookingDetails.Count || options.Count != optionIds.Length)
                return Result<BookingDto>.Conflict("Lịch có tùy chọn dịch vụ không còn hợp lệ.");

            // 3. Ghi giờ check-in (giữ giờ cũ nếu đã có).
            booking.CheckIn ??= BookingEntity.UtcNow();
        }
        else
        {
            // Chốt lịch: lịch phải CONFIRMED, đã bàn giao đủ dòng và mọi dòng đã kết thúc.
            // D-24: lịch đã check-in không hủy được nên vẫn chốt khi mọi dòng dừng vì sự cố; khi đó không lập hóa đơn.
            var allFinished = booking.BookingDetails.All(d => d.IsFinished());
            if (booking.Status != BookingStatus.CONFIRMED || !booking.HasCompleteHandoff() || !allFinished)
                return Result<BookingDto>.Conflict("Cần bàn giao đủ dòng và mọi dòng đã kết thúc để chốt lịch.");
        }

        booking.Status = target;
        return null;
    }

    // Hủy lịch hẹn và các dòng dịch vụ. D-24: chỉ lịch PENDING (chưa check-in) được hủy.
    public Task<Result<BookingDto>> CancelAsync(long id, BookingActor actor, CancellationToken ct)
        => UpdateInTransactionAsync(id, actor, async (booking, token) =>
        {
            // 1. Lịch đã hủy rồi thì trả kết quả hiện tại (gọi lại nhiều lần vẫn an toàn).
            if (booking.Status == BookingStatus.CANCELLED)
                return Result<BookingDto>.Success(ToDto(booking));

            // 2. Chỉ lịch PENDING mới được hủy.
            if (booking.Status == BookingStatus.CONFIRMED)
                return Result<BookingDto>.Conflict(
                    "Lịch đã check-in không được hủy. Dịch vụ không thực hiện được thì báo sự cố trên phiên rồi chốt lịch.");
            if (booking.Status != BookingStatus.PENDING)
                return Result<BookingDto>.Conflict("Lịch không đủ điều kiện hủy.");

            // 3. Đánh dấu hủy lịch và từng dòng dịch vụ.
            foreach (var detail in booking.BookingDetails)
                detail.Status = BookingDetailStatus.CANCELLED;
            booking.Status = BookingStatus.CANCELLED;

            // 4. Ghi thời điểm hủy và người hủy (D-11) rồi lưu.
            var now = BookingEntity.UtcNow();
            booking.CancelledAt ??= now;
            booking.CancelledByAccountId ??= actor.AccountId;
            return await SaveAsync(booking, now, token);
        }, ct);

    // Kiểm tra quyền, mở giao dịch, khóa và đọc lịch hẹn rồi gọi hàm `update` để sửa lịch đó.
    private Task<Result<BookingDto>> UpdateInTransactionAsync(
        long id, BookingActor actor, Func<BookingEntity, CancellationToken, Task<Result<BookingDto>>> update,
        CancellationToken ct)
    {
        if (!actor.IsFrontDesk)
            return Task.FromResult(Result<BookingDto>.Forbidden(NotAllowed));

        return repository.InTransactionAsync(async token =>
        {
            var booking = await repository.GetForUpdateAsync(id, token);
            if (booking is null)
                return Result<BookingDto>.NotFound(BookingNotFound);
            return await update(booking, token);
        }, ct);
    }

    // Cập nhật thời điểm sửa, lưu lịch hẹn và trả DTO.
    private async Task<Result<BookingDto>> SaveAsync(BookingEntity booking, DateTime now, CancellationToken ct)
    {
        booking.UpdatedAt = now;
        await repository.SaveChangesAsync(ct);
        return Result<BookingDto>.Success(ToDto(booking));
    }

    // Tra tùy chọn đang hoạt động (kết quả là từ điển theo mã) và ghi lỗi cho các mã không dùng được.
    private async Task<Dictionary<long, BookableServiceOption>> GetOptionsAsync(
        IReadOnlyList<long> ids, Dictionary<string, string[]> errors, CancellationToken ct)
    {
        var activeOptions = await resources.GetActiveServiceOptionsAsync(ids, ct);
        var options = activeOptions.ToDictionary(o => o.Id);

        var unavailable = ids.Where(id => !options.ContainsKey(id)).ToArray();
        if (unavailable.Length > 0)
            errors["serviceOptionIds"] = [$"Tùy chọn không tồn tại hoặc option/service/category không ACTIVE: {string.Join(", ", unavailable)}."];
        return options;
    }

    // Ghi lỗi khi thời điểm hẹn thiếu, không ở UTC hoặc nằm ngoài phạm vi hỗ trợ.
    private static void ValidateUtc(DateTime? value, Dictionary<string, string[]> errors)
    {
        var isValid = value.HasValue
            && value.Value.Kind == DateTimeKind.Utc
            && value.Value != DateTime.MinValue
            && value.Value != DateTime.MaxValue;
        if (!isValid)
            errors["bookingTime"] = ["Giờ hẹn phải hợp lệ và ở UTC (hậu tố Z)."];
    }

    // Giờ hẹn không được ở quá khứ; cho phép lệch đồng hồ nhỏ khi quầy đặt lịch cho khách đang có mặt.
    // Bỏ qua nếu giờ hẹn đã bị báo lỗi ở ValidateUtc.
    private static void ValidateNotPast(DateTime? value, Dictionary<string, string[]> errors)
    {
        if (errors.ContainsKey("bookingTime") || value is null)
            return;
        if (value.Value < DateTime.UtcNow - PastBookingTolerance)
            errors["bookingTime"] = ["Giờ hẹn không được ở quá khứ."];
    }

    // BR-RES-05: tùy chọn phải đúng loài của thú cưng; nếu đã biết cân nặng thì phải nằm trong khoảng của tùy chọn.
    // Thú cưng chưa có cân nặng vẫn đặt được, quầy cân và chọn lại tùy chọn khi tiếp nhận.
    private static void ValidatePetFit(
        BookingCustomerDto pet, IEnumerable<BookableServiceOption> options, Dictionary<string, string[]> errors)
    {
        var mismatched = new List<long>();
        foreach (var option in options)
        {
            // Tùy chọn có ghi loài (Species khác null) thì loài của thú cưng phải trùng.
            var wrongSpecies = option.Species is not null
                && !string.Equals(option.Species, pet.Species, StringComparison.OrdinalIgnoreCase);

            // Thú cưng đã có cân nặng thì cân nặng phải nằm trong [MinWeight, MaxWeight].
            var wrongWeight = pet.WeightKg.HasValue
                && (pet.WeightKg.Value < option.MinWeight || pet.WeightKg.Value > option.MaxWeight);

            if (wrongSpecies || wrongWeight)
                mismatched.Add(option.Id);
        }

        if (mismatched.Count > 0)
            errors["serviceOptionIds"] =
                [$"Tùy chọn không phù hợp loài hoặc cân nặng của thú cưng: {string.Join(", ", mismatched)}."];
    }

    // Kiểm tra danh sách mã tùy chọn có phần tử, hợp lệ và không trùng.
    private static void ValidateServices(IReadOnlyList<long>? ids, Dictionary<string, string[]> errors)
    {
        if (ids is null || ids.Count == 0)
        {
            errors["serviceOptionIds"] = ["Cần ít nhất một tùy chọn dịch vụ."];
            return;
        }

        var hasInvalidId = ids.Any(id => id <= 0);
        var hasDuplicate = ids.Distinct().Count() != ids.Count;
        if (hasInvalidId || hasDuplicate)
            errors["serviceOptionIds"] = ["ID tùy chọn phải lớn hơn 0 và không được trùng."];
    }

    // Kiểm tra số liên hệ; trả null nếu không hợp lệ.
    // Số di động Việt Nam dạng quốc tế (+843…, +845…, +847…, +848…, +849…) được đổi về dạng nội địa 0….
    private static string? NormalizePhone(string? value)
    {
        // 1. Bỏ khoảng trắng hai đầu.
        var phone = value?.Trim();
        if (string.IsNullOrEmpty(phone))
            return null;

        // 2. Phần sau dấu + (nếu có) phải có 7–15 chữ số.
        var digits = phone.StartsWith('+') ? phone[1..] : phone;
        if (digits.Length < 7 || digits.Length > 15 || !digits.All(char.IsAsciiDigit))
            return null;

        // 3. Đổi +84xxxxxxxxx (12 ký tự, đầu số di động) thành 0xxxxxxxxx.
        var isVietnameseMobile = phone.Length == 12
            && phone.StartsWith("+84", StringComparison.Ordinal)
            && "35789".Contains(phone[3]);
        if (isVietnameseMobile)
            return "0" + phone[3..];
        return phone;
    }

    // Chuyển trạng thái lịch hẹn thành thứ tự dùng khi phân trang (giống thứ tự sắp xếp trong repository).
    private static int StatusOrder(BookingStatus status) => status switch
    {
        BookingStatus.COMPLETED => 0,
        BookingStatus.CONFIRMED => 1,
        BookingStatus.PENDING => 2,
        BookingStatus.CANCELLED => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    // Giải mã cursor (chuỗi Base64Url chứa JSON) và kiểm tra các giá trị bên trong.
    private static bool TryReadCursor(string value, out BookingCursor? cursor)
    {
        cursor = null;
        if (value.Length == 0 || value.Length > 256)
            return false;

        try
        {
            cursor = JsonSerializer.Deserialize<BookingCursor>(WebEncoders.Base64UrlDecode(value));
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            // Chuỗi không phải Base64Url hoặc không phải JSON hợp lệ.
            return false;
        }

        if (cursor is null)
            return false;
        var validOrder = cursor.StatusOrder >= 0 && cursor.StatusOrder <= 4;
        var validTime = cursor.BookingTime is null || cursor.BookingTime.Value.Kind == DateTimeKind.Utc;
        return validOrder && cursor.Id > 0 && validTime;
    }

    // Chuyển lịch hẹn cùng các chi tiết và giá đã lưu sang DTO.
    private static BookingDto ToDto(BookingEntity booking)
        => new(booking.Id, booking.CustomerId, booking.PetId, booking.BookingTime,
            booking.CheckIn, booking.CheckOut, booking.Note, booking.Status, booking.CreatedAt, booking.UpdatedAt,
            booking.BookingDetails.OrderBy(d => d.Id).Select(d => new BookingDetailDto(
                d.Id, d.ServiceOptionsId, d.UnitPrice, d.Status)).ToArray(),
            booking.ContactName, booking.ContactPhone, booking.SessionsCreatedAt, booking.CancelledAt);
}
