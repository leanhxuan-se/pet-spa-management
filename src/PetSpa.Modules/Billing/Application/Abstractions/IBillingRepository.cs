using System.Data.Common;
using PetSpa.Modules.Billing.Application.Dtos;
using PetSpa.Modules.Billing.Domain.Entities;
using PetSpa.SharedKernel.Application.Abstractions;

namespace PetSpa.Modules.Billing.Application.Abstractions;

internal interface IBillingRepository
{
    Task<Invoice?> FindActiveAsync(long bookingId, CancellationToken ct);
    Task<Invoice?> GetAsync(long id, CancellationToken ct);
    Task<IReadOnlyList<Invoice>> ReadPageAsync(InvoiceQuery query, CancellationToken ct);
    Task<bool> TryAddAsync(Invoice invoice, CancellationToken ct);
    Task<Payment?> FindPaymentAsync(string idempotencyKey, CancellationToken ct);
    Task<Result<T>> WithLockedInvoiceAsync<T>(long id,
        Func<Invoice, DbTransaction, Task<Result<T>>> action, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}
