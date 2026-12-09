// Định nghĩa yêu cầu xác nhận hoặc hoàn tất lịch hẹn.
using System.Text.Json.Serialization;

namespace PetSpa.Modules.Booking.Endpoints.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ChangeBookingStatusRequest([property: JsonRequired] string Status);
