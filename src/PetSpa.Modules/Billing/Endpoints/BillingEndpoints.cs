using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using PetSpa.Modules.Billing.Application.Dtos;
using PetSpa.Modules.Billing.Application.Services;
using PetSpa.Modules.Billing.Domain.Enums;
using PetSpa.Modules.Billing.Endpoints.Requests;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Application.Authentication;

namespace PetSpa.Modules.Billing.Endpoints;

internal static class BillingEndpoints
{
    private const string InvoiceById = "GetInvoiceById";

    internal static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/invoices").WithTags("Billing")
            .RequireAuthorization(AuthorizationPolicies.FrontDesk);
        group.MapGet("/", ListAsync).WithName("ListInvoices")
            .Produces<InvoicePageDto>().ProducesValidationProblem();
        group.MapGet("/{id:long}", GetAsync).WithName(InvoiceById)
            .Produces<InvoiceDto>().ProducesProblem(StatusCodes.Status404NotFound);
        group.MapPost("/", CreateAsync).WithName("CreateInvoice")
            .Produces<InvoiceDto>().Produces<InvoiceDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapPut("/{id:long}/discount", SetDiscountAsync).WithName("SetInvoiceDiscount")
            .RequireAuthorization(policy => policy.RequireRole(AccountRoles.Manager))
            .Produces<InvoiceSummaryDto>().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapPost("/{id:long}/payments", RecordPaymentAsync).WithName("RecordInvoicePayment")
            .Produces<PaymentReceiptDto>().Produces<PaymentReceiptDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return app;
    }

    private static async Task<IResult> ListAsync(long? bookingId, string? status, DateTimeOffset? from, DateTimeOffset? to,
        long? cursor, int? pageSize, BillingService service, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var parsed = ParseEnum<InvoiceStatus>(status);
        if (status is not null && parsed is null)
            errors[nameof(status)] = ["Trạng thái hóa đơn không hợp lệ."];
        if (bookingId is <= 0)
            errors[nameof(bookingId)] = ["Mã lịch hẹn phải lớn hơn 0."];
        if (from >= to)
            errors[nameof(to)] = ["Thời điểm kết thúc phải sau thời điểm bắt đầu."];
        if (cursor is <= 0)
            errors[nameof(cursor)] = ["Cursor phải lớn hơn 0."];
        if (pageSize is < 1 or > 100)
            errors[nameof(pageSize)] = ["Kích thước trang phải từ 1 đến 100."];
        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        return Results.Ok(await service.ReadPageAsync(
            new(bookingId, parsed, from?.UtcDateTime, to?.UtcDateTime, cursor, pageSize ?? 20), ct));
    }

    private static async Task<IResult> GetAsync(long id, BillingService service, CancellationToken ct)
        => ToHttpResult(await service.GetAsync(id, ct));

    private static async Task<IResult> CreateAsync(CreateInvoiceRequest request, BillingService service, CancellationToken ct)
        => ToHttpResult(await service.CreateAsync(request.BookingId, ct),
            invoice => Results.CreatedAtRoute(InvoiceById, new { id = invoice.Id }, invoice));

    private static async Task<IResult> SetDiscountAsync(long id, SetInvoiceDiscountRequest request,
        BillingService service, CancellationToken ct)
        => ToHttpResult(await service.SetDiscountAsync(id, request.DiscountAmount, ct));

    private static async Task<IResult> RecordPaymentAsync(long id, RecordInvoicePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, BillingService service, CancellationToken ct)
    {
        if (idempotencyKey is not { Length: > 0 and <= 255 } ||
            idempotencyKey.Any(character => character is < '!' or > '~' or ','))
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["Idempotency-Key"] = ["Cần một khóa hợp lệ từ 1 đến 255 ký tự ASCII hiển thị, không chứa dấu phẩy."]
            });

        var reference = request.TransactionReference?.Trim();
        return ToHttpResult(await service.RecordPaymentAsync(id, idempotencyKey, request.Amount,
            ParseEnum<PaymentMethod>(request.PaymentMethod), string.IsNullOrEmpty(reference) ? null : reference, ct),
            receipt => Results.CreatedAtRoute(InvoiceById, new { id }, receipt));
    }

    private static T? ParseEnum<T>(string? value) where T : struct, Enum
        => Enum.TryParse<T>(value, ignoreCase: true, out var parsed) &&
            string.Equals(Enum.GetName(parsed), value, StringComparison.OrdinalIgnoreCase) ? parsed : null;

    private static IResult ToHttpResult<T>(Result<T> result, Func<T, IResult>? onCreated = null)
    {
        return result.Status switch
        {
            ResultStatus.Success => Results.Ok(result.Value),
            ResultStatus.Created => onCreated!(result.Value!),
            ResultStatus.BadRequest => Results.ValidationProblem(result.Errors!),
            ResultStatus.ValidationFailed => Results.ValidationProblem(result.Errors!, statusCode: StatusCodes.Status422UnprocessableEntity),
            ResultStatus.NotFound => Problem(StatusCodes.Status404NotFound),
            ResultStatus.Conflict => Problem(StatusCodes.Status409Conflict),
            ResultStatus.ServiceUnavailable => Problem(StatusCodes.Status503ServiceUnavailable),
            _ => throw new InvalidOperationException("Unsupported billing result.")
        };

        IResult Problem(int statusCode) => Results.Problem(statusCode: statusCode, detail: result.Errors!["message"][0]);
    }
}
