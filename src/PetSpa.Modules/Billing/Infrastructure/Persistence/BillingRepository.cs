using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PetSpa.Modules.Billing.Application.Abstractions;
using PetSpa.Modules.Billing.Application.Dtos;
using PetSpa.Modules.Billing.Domain.Entities;
using PetSpa.Modules.Billing.Infrastructure.Persistence.Configurations;
using PetSpa.SharedKernel.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace PetSpa.Modules.Billing.Infrastructure.Persistence;

internal sealed class BillingRepository(BillingDbContext db, ILogger<BillingRepository> logger) : IBillingRepository
{
    public Task<Invoice?> FindActiveAsync(long bookingId, CancellationToken ct)
        => Details().AsNoTracking().Where(Invoice.ActiveForBookings([bookingId])).SingleOrDefaultAsync(ct);

    public Task<Invoice?> GetAsync(long id, CancellationToken ct)
        => Details().AsNoTracking().SingleOrDefaultAsync(invoice => invoice.Id == id, ct);

    public async Task<IReadOnlyList<Invoice>> ReadPageAsync(InvoiceQuery query, CancellationToken ct)
    {
        var invoices = db.Invoices.AsNoTracking();
        if (query.BookingId is { } bookingId)
            invoices = invoices.Where(invoice => invoice.BookingId == bookingId);
        if (query.Status is { } status)
            invoices = invoices.Where(invoice => invoice.Status == status);
        if (query.From is { } from)
            invoices = invoices.Where(invoice => invoice.CreatedAt >= from);
        if (query.To is { } to)
            invoices = invoices.Where(invoice => invoice.CreatedAt < to);
        if (query.Cursor is { } cursor)
            invoices = invoices.Where(invoice => invoice.Id < cursor);

        return await invoices.OrderByDescending(invoice => invoice.Id).Take(query.PageSize + 1).ToListAsync(ct);
    }

    public async Task<bool> TryAddAsync(Invoice invoice, CancellationToken ct)
    {
        db.Invoices.Add(invoice);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: InvoiceConfiguration.ActiveBookingIndex })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public Task<Payment?> FindPaymentAsync(string idempotencyKey, CancellationToken ct)
        => db.Payments.AsNoTracking().SingleOrDefaultAsync(payment => payment.IdempotencyKey == idempotencyKey, ct);

    public async Task<Result<T>> WithLockedInvoiceAsync<T>(long id,
        Func<Invoice, DbTransaction, Task<Result<T>>> action, CancellationToken ct)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var locked = await db.Database.SqlQuery<long>(
                $"""SELECT id AS "Value" FROM billing.invoice WHERE id = {id} FOR UPDATE""").ToListAsync(ct);
            if (locked.Count == 0)
                return Result<T>.NotFound("Không tìm thấy hóa đơn.");

            var invoice = await Details().SingleAsync(invoice => invoice.Id == id, ct);
            var result = await action(invoice, transaction.GetDbTransaction());
            if (result.Status is ResultStatus.Success or ResultStatus.Created)
                await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PaymentConfiguration.IdempotencyIndex or PaymentConfiguration.TransactionReferenceIndex
        })
        {
            logger.LogWarning("Payment for invoice {InvoiceId} rolled back: {Constraint} already used by another payment.",
                id, ((PostgresException)error.InnerException!).ConstraintName);
            return Result<T>.Conflict("Idempotency-Key hoặc mã giao dịch đã được sử dụng.");
        }
        catch (Exception error) when (IsTransient(error))
        {
            logger.LogWarning(error, "Invoice {InvoiceId} change rolled back after a transient database error.", id);
            return Result<T>.ServiceUnavailable("Tạm thời không thể lưu hóa đơn. Vui lòng thử lại.");
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    private IQueryable<Invoice> Details() => db.Invoices.Include(invoice => invoice.Items).Include(invoice => invoice.Payments);

    private static bool IsTransient(Exception error) => error switch
    {
        NpgsqlException databaseError => databaseError.IsTransient,
        TimeoutException => true,
        DbUpdateException { InnerException: { } inner } => IsTransient(inner),
        InvalidOperationException { InnerException: { } inner } => IsTransient(inner),
        _ => false
    };
}
