using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using PetSpa.Modules.Auth.Infrastructure.Tokens;
using PetSpa.Modules.Billing.Domain.Entities;
using PetSpa.Modules.Billing.Domain.Enums;
using PetSpa.Modules.Booking.Domain.Entities;
using PetSpa.Modules.Booking.Domain.Enums;
using PetSpa.Modules.Customer.Application.Validators;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.Modules.Operation.Application.Services;
using PetSpa.Modules.Resource.Application.Validators;
using PetSpa.Modules.Resource.Endpoints.Requests;
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;
using PetSpa.SharedKernel.Http;

Equal("0901234567", AccountPhone.Normalize("  +84901234567  "), "Normalize a Vietnamese mobile number");
Equal(true, AccountPhone.IsVietnameseMobile("0901234567"), "Accept a domestic mobile number");
Equal(false, AccountPhone.IsVietnameseMobile("+84281234567"), "Reject a landline as a mobile number");
Equal(false, AccountPhone.IsVietnameseMobile("090123456"), "Reject incomplete mobile numbers");

var activation = new ActivationTokens(new EphemeralDataProtectionProvider());
var token = activation.Issue(21, "0901234567");
Equal(true, activation.Matches(token, 21, "0901234567"), "Auth accepts a token for its own customer");
Equal(false, activation.Matches(token, 22, "0901234567"), "Auth rejects a token for another customer ID");
Equal(false, activation.Matches(token, 21, "0901234568"), "Auth rejects a token for another phone");
Equal(false, activation.Matches("invalid-token", 21, "0901234567"), "Auth rejects malformed tokens");
Console.WriteLine("PASS Unit Auth: activation is bound to the customer ID and phone.");

var activeInvoice = Invoice.ActiveForBookings([21]).Compile();
Equal(true, activeInvoice(new Invoice { BookingId = 21, Status = InvoiceStatus.PAID }), "Billing includes paid invoices");
Equal(false, activeInvoice(new Invoice { BookingId = 21, Status = InvoiceStatus.CANCELLED }), "Billing excludes cancelled invoices");
Equal(false, activeInvoice(new Invoice { BookingId = 22, Status = InvoiceStatus.UNPAID }), "Billing excludes unrequested bookings");
Console.WriteLine("PASS Unit Billing: active invoice selection.");

var customerValidator = new CreateCustomerRequestValidator();
var validCustomer = new CreateCustomerRequest("  Customer  ", "+84901234567", Email: " Customer@example.test ");
Equal(true, customerValidator.Validate(validCustomer).IsValid, "Customer accepts a valid profile with optional whitespace");
var customerErrors = customerValidator.Validate(validCustomer with
    { FullName = " ", Phone = "123", Status = CustomerStatus.INACTIVE });
Equal(true, customerErrors.Errors.Select(error => error.PropertyName).ToHashSet()
    .SetEquals(["FullName", "Phone", "Status"]), "Customer rejects an empty name, invalid phone and inactive new profile");
Console.WriteLine("PASS Unit Customer: validates new profiles.");

var categoryValidator = new CreateCategoryRequestValidator();
Equal(true, categoryValidator.Validate(new CreateCategoryRequest("  " + new string('a', 100) + "  ")).IsValid,
    "Resource checks the name length after trimming");
Equal(true, categoryValidator.Validate(new CreateCategoryRequest(new string('a', 101), Status: (ResourceStatus)999))
    .ToDictionary().Keys.ToHashSet().SetEquals(["Name", "Status"]), "Resource rejects overlong names and unknown statuses");
Equal(true, new SaveServiceRequestValidator().Validate(new SaveServiceRequest(0, "Bath")).ToDictionary()
    .ContainsKey("CategoryId"), "Resource rejects an invalid parent reference");
var optionValidator = new SaveServiceOptionRequestValidator();
Equal(true, optionValidator.Validate(new SaveServiceOptionRequest(1, PetSpa.Modules.Resource.Domain.Enums.Species.DOG, null, 10m, 30, 100_000.25m)).IsValid,
    "Resource accepts an option with an open minimum weight");
Equal(true, optionValidator.Validate(new SaveServiceOptionRequest(1, PetSpa.Modules.Resource.Domain.Enums.Species.DOG, 10m, 5m, 0, 1.001m)).ToDictionary().Keys
    .ToHashSet().SetEquals(["MaxWeight", "DurationMinutes", "UnitPrice"]),
    "Resource rejects an inverted weight range, zero duration and sub-dong prices");
Console.WriteLine("PASS Unit Resource: validates catalog names, statuses, parents and option ranges.");

var shiftDate = new DateOnly(2026, 1, 1);
var shiftStart = new TimeOnly(9, 0);
var shiftEnd = new TimeOnly(12, 0);
var shiftErrors = new Dictionary<string, string[]>();
StaffShiftService.ValidateShiftDateAndTime(shiftDate, shiftStart, shiftEnd, shiftErrors);
Equal(0, shiftErrors.Count, "Operation accepts a shift within one day");
StaffShiftService.ValidateShiftDateAndTime(DateOnly.MinValue, shiftStart, shiftStart, shiftErrors);
Equal(true, shiftErrors.Keys.ToHashSet().SetEquals(["shiftDate", "time"]), "Operation rejects a sentinel date and a zero-length shift");
Console.WriteLine("PASS Unit Operation: validates shift dates and time ranges.");

var time = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
var booking = new Booking
{
    BookingDetails =
    [
        new BookingDetail { Id = 21 },
        new BookingDetail { Id = 22, Status = BookingDetailStatus.CANCELLED },
        new BookingDetail { Id = 23 }
    ]
};
Equal(false, booking.HasCompleteHandoff(), "Reject a missing handoff marker");
booking.SessionsCreatedAt = time;
booking.HandedOffDetailIds = [21];
Equal(false, booking.HasCompleteHandoff(), "Reject a handoff missing an active detail");
booking.HandedOffDetailIds = [21, 23, 99];
Equal(false, booking.HasCompleteHandoff(), "Reject a handoff containing a foreign detail");
booking.HandedOffDetailIds = [21, 23, 23];
Equal(false, booking.HasCompleteHandoff(), "Reject a duplicate detail");
booking.HandedOffDetailIds = [23, 21];
Equal(true, booking.HasCompleteHandoff(), "Accept all active details with a cancelled detail omitted");
booking.LegacyHandoffNeedsReview = true;
Equal(false, booking.HasCompleteHandoff(), "Reject a legacy handoff awaiting review");

Console.WriteLine("PASS Unit Booking: handoff details are complete and consistent.");

(Result<int> Result, int Status, string Code)[] problemCases =
[
    (Result<int>.ValidationFailed(new Dictionary<string, string[]> { ["name"] = ["Bắt buộc."] }), 400, ProblemCodes.ValidationFailed),
    (Result<int>.BadRequest("name", "Sai."), 400, ProblemCodes.ValidationFailed),
    (Result<int>.TimeError("Khoảng giờ sai."), 400, ProblemCodes.InvalidTimeRange),
    (Result<int>.UnActive("staffId", "Ngừng hoạt động."), 400, ProblemCodes.Inactive),
    (Result<int>.Unauthorized("Hết phiên."), 401, ProblemCodes.Unauthorized),
    (Result<int>.Forbidden("Thiếu quyền."), 403, ProblemCodes.Forbidden),
    (Result<int>.NotFound("Không thấy."), 404, ProblemCodes.ResourceNotFound),
    (Result<int>.Duplicate("phone", "Trùng."), 409, ProblemCodes.Duplicate),
    (Result<int>.Conflict("Sai trạng thái."), 409, ProblemCodes.Conflict),
    (Result<int>.Unprocessable(new Dictionary<string, string[]> { ["amount"] = ["Sai số tiền."] }), 422, ProblemCodes.Unprocessable),
    (Result<int>.ServiceUnavailable("Thử lại."), 503, ProblemCodes.TemporaryFailure)
];
foreach (var (result, status, code) in problemCases)
{
    var problem = (ProblemHttpResult)result.ToHttpResult();
    Equal(status, problem.StatusCode, $"{result.Status} maps to HTTP {status}");
    Equal(code, problem.ProblemDetails.Extensions["code"] as string, $"{result.Status} carries code {code}");
    Equal(true, !string.IsNullOrEmpty(problem.ProblemDetails.Detail), $"{result.Status} carries a readable detail");
}
var fieldProblem = (ProblemHttpResult)Result<int>.BadRequest("name", "Sai.").ToHttpResult();
Equal(true, fieldProblem.ProblemDetails is HttpValidationProblemDetails { Errors.Count: 1 },
    "Field errors are returned in the errors member");
var messageProblem = (ProblemHttpResult)Result<int>.NotFound("Không thấy.").ToHttpResult();
Equal(false, messageProblem.ProblemDetails is HttpValidationProblemDetails,
    "A single message is returned as detail without an errors member");
Equal(StatusCodes.Status200OK, ((IStatusCodeHttpResult)Result<int>.Success(1).ToHttpResult()).StatusCode, "Success maps to 200");
Equal(StatusCodes.Status201Created, ((IStatusCodeHttpResult)Result<int>.Created(1).ToHttpResult()).StatusCode, "Created maps to 201");
Equal(StatusCodes.Status204NoContent, ((IStatusCodeHttpResult)Result<int>.NoContent().ToHttpResult()).StatusCode, "NoContent maps to 204");
Console.WriteLine("PASS Unit SharedKernel: results map to one ProblemDetails format with stable codes.");

static void Equal<T>(T expected, T actual, string scenario)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{scenario}: expected {expected}, got {actual}.");
}
