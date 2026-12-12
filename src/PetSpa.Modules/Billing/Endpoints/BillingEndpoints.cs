using System.Security.Claims;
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
using PetSpa.SharedKernel.Http;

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
        // PATCH hóa đơn: hiện chỉ cho đặt số tiền giảm khi hóa đơn còn UNPAID (lễ tân và quản lý, theo chính sách FrontDesk của nhóm).
        group.MapPatch("/{id:long}", UpdateAsync).WithName("UpdateInvoice")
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
            return ApiProblems.Validation(errors);

        return Results.Ok(await service.ReadPageAsync(
            new(bookingId, parsed, from?.UtcDateTime, to?.UtcDateTime, cursor, pageSize ?? 20), ct));
    }

    private static async Task<IResult> GetAsync(long id, BillingService service, CancellationToken ct)
        => (await service.GetAsync(id, ct)).ToHttpResult();

    private static async Task<IResult> CreateAsync(CreateInvoiceRequest request, BillingService service, CancellationToken ct)
        => (await service.CreateAsync(request.BookingId, ct)).ToHttpResult(
            onCreated: invoice => Results.CreatedAtRoute(InvoiceById, new { id = invoice.Id }, invoice));

    private static async Task<IResult> UpdateAsync(long id, UpdateInvoiceRequest request,
        BillingService service, CancellationToken ct)
        => (await service.SetDiscountAsync(id, request.DiscountAmount, ct)).ToHttpResult();

    private static async Task<IResult> RecordPaymentAsync(long id, RecordInvoicePaymentRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, BillingService service, ClaimsPrincipal user,
        CancellationToken ct)
    {
        if (idempotencyKey is not { Length: > 0 and <= 255 } ||
            idempotencyKey.Any(character => character is < '!' or > '~' or ','))
            return ApiProblems.Validation(new Dictionary<string, string[]>
            {
                ["Idempotency-Key"] = ["Cần một khóa hợp lệ từ 1 đến 255 ký tự ASCII hiển thị, không chứa dấu phẩy."]
            });

        var reference = request.TransactionReference?.Trim();
        var result = await service.RecordPaymentAsync(id, idempotencyKey, request.Amount,
            ParseEnum<PaymentMethod>(request.PaymentMethod), string.IsNullOrEmpty(reference) ? null : reference,
            user.GetAccountId(), ct);
        return result.ToHttpResult(onCreated: receipt => Results.CreatedAtRoute(InvoiceById, new { id }, receipt));
    }

    private static T? ParseEnum<T>(string? value) where T : struct, Enum
        => Enum.TryParse<T>(value, ignoreCase: true, out var parsed) &&
            string.Equals(Enum.GetName(parsed), value, StringComparison.OrdinalIgnoreCase) ? parsed : null;
}
