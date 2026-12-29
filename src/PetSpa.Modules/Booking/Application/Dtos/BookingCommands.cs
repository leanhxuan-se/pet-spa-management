// Định nghĩa dữ liệu yêu cầu tạo, cập nhật một phần và chuyển trạng thái lịch hẹn.
using System.Text.Json.Serialization;
using PetSpa.Modules.Booking.Domain.Enums;

namespace PetSpa.Modules.Booking.Application.Dtos;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record CreateBookingCommand(
    long CustomerId, long PetId, DateTime BookingTime, string? Note,
    IReadOnlyList<long>? ServiceOptionIds);

// Body của PATCH /api/bookings/{id}: trường nào có mặt thì cập nhật phần đó, trường không gửi giữ nguyên.
// Thứ tự áp dụng trong một giao dịch: thông tin lịch, danh sách dịch vụ, rồi chuyển trạng thái.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed class UpdateBookingCommand
{
    // Trạng thái đích được phép chuyển qua PATCH.
    public const string Confirmed = "confirmed";
    public const string Completed = "completed";

    [JsonIgnore]
    public bool HasBookingTime { get; private set; }

    [JsonIgnore]
    public bool HasContactName { get; private set; }

    [JsonIgnore]
    public bool HasContactPhone { get; private set; }

    [JsonIgnore]
    public bool HasNote { get; private set; }

    [JsonIgnore]
    public bool HasServiceOptionIds { get; private set; }

    [JsonIgnore]
    public bool HasStatus { get; private set; }

    // Có ít nhất một trường thông tin lịch (giờ hẹn, liên hệ, ghi chú).
    [JsonIgnore]
    public bool HasDetails => HasBookingTime || HasContactName || HasContactPhone || HasNote;

    public DateTime? BookingTime
    {
        get;
        init { field = value; HasBookingTime = true; }
    }

    public string? ContactName
    {
        get;
        init { field = value; HasContactName = true; }
    }

    public string? ContactPhone
    {
        get;
        init { field = value; HasContactPhone = true; }
    }

    public string? Note
    {
        get;
        init { field = value; HasNote = true; }
    }

    // Thay toàn bộ tập tùy chọn dịch vụ của lịch trước bàn giao.
    public IReadOnlyList<long>? ServiceOptionIds
    {
        get;
        init { field = value; HasServiceOptionIds = true; }
    }

    // "confirmed" (tiếp nhận) hoặc "completed" (chốt lịch).
    public string? Status
    {
        get;
        init { field = value; HasStatus = true; }
    }

    // Đổi tên trạng thái HTTP sang trạng thái nghiệp vụ; null khi giá trị không được phép.
    public static BookingStatus? ParseStatus(string? value) => value?.ToLowerInvariant() switch
    {
        Confirmed => BookingStatus.CONFIRMED,
        Completed => BookingStatus.COMPLETED,
        _ => null
    };
}

internal sealed record BookingListQuery(
    DateOnly? Date, BookingStatus? Status, long? CustomerId, string? ContactPhone, string? Cursor, int? PageSize);
