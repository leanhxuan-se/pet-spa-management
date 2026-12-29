// Định nghĩa dữ liệu gửi lên khi lập hóa đơn, giảm giá và ghi nhận khoản thu.
using System.Text.Json.Serialization;

namespace PetSpa.Modules.Billing.Endpoints.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record CreateInvoiceRequest(long BookingId);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record UpdateInvoiceRequest(decimal? DiscountAmount);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record RecordInvoicePaymentRequest(decimal? Amount, string? PaymentMethod, string? TransactionReference);
