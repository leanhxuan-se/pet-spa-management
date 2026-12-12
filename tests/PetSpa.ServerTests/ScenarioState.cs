namespace PetSpa.ServerTests;

// Dữ liệu một bước tạo ra để các bước sau dùng: token, mã khách, danh mục, booking, phiên và hóa đơn.
internal sealed class ScenarioState
{
    // Auth
    public string Admin { get; set; } = "";
    public long AdminId { get; set; }
    public string Manager { get; set; } = "";
    public string Desk { get; set; } = "";
    public string Staff { get; set; } = "";
    public long StaffId { get; set; }

    // Customer
    public string Customer { get; set; } = "";
    public long CustomerId { get; set; }
    public long OtherId { get; set; }
    public long PetId { get; set; }

    // Resource
    public long CategoryId { get; set; }
    public long ServiceId { get; set; }
    public long FirstOption { get; set; }
    public long SecondOption { get; set; }

    // Booking
    public DateTime Start { get; set; }
    public BookingRequest BookingBody { get; set; } = null!;
    public long BookingId { get; set; }
    public string BookingPath => $"/api/bookings/{BookingId}";
    public long FirstDetail { get; set; }
    public long SecondDetail { get; set; }

    // Operation
    public long RoomId { get; set; }
    public long ReserveRoomId { get; set; }
    public long ReserveStaffId { get; set; }
    public long ReserveAfternoonShift { get; set; }
    public string FirstSession { get; set; } = "";
    public string SecondSession { get; set; } = "";
    public long AssignmentId { get; set; }
    public long ReminderId { get; set; }

    // Billing
    public long FirstInvoiceId { get; set; }
    public long InvoiceId { get; set; }
    public string InvoicePath => $"/api/invoices/{InvoiceId}";
    public DateTime ReplacementCreatedAt { get; set; }
    public long PaymentId { get; set; }
}

// Body của POST /api/bookings; JsonContent dùng camelCase nên khớp hợp đồng API.
internal sealed record BookingRequest(long CustomerId, long PetId, DateTime BookingTime, long[] ServiceOptionIds);
