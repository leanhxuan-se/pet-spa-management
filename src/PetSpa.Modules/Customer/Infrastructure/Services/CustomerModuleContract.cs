// Xử lý thao tác xác minh chủ nuôi và tra thông tin khách hàng để đặt lịch.
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Customer.Contracts;
using PetSpa.Modules.Customer.Contracts.Dtos;
using PetSpa.Modules.Customer.Domain.Entities;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.Modules.Customer.Infrastructure.Persistence;

namespace PetSpa.Modules.Customer.Infrastructure.Services;

internal sealed class CustomerModuleContract(CustomerDbContext db) : ICustomerModule
{
    // Lấy thông tin chủ nuôi và thú cưng đang hoạt động để tạo lịch hẹn.
    public Task<BookingCustomerDto?> GetBookingCustomerAsync(
        long customerId, long petId, CancellationToken cancellationToken = default)
        => FindActivePair(customerId, petId)
            .Select(p => new BookingCustomerDto(
                p.CustomerId, p.Id, p.Customer.FullName, p.Customer.Phone, p.Species.ToString(), p.Weight))
            .SingleOrDefaultAsync(cancellationToken);

    // Lấy tên và số điện thoại của khách hàng đang hoạt động để điền liên hệ lịch hẹn.
    public Task<BookingContactDto?> GetBookingContactAsync(long customerId, CancellationToken ct = default)
        => db.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => new BookingContactDto(c.Id, c.FullName, c.Phone))
            .SingleOrDefaultAsync(ct);

    // Lấy thông tin chăm sóc của các thú cưng, không lọc theo trạng thái.
    public async Task<IReadOnlyList<PetCareInfoDto>> GetPetCareInfosAsync(
        IReadOnlyCollection<long> petIds, CancellationToken ct = default)
    {
        if (petIds.Count == 0)
            return [];

        var pets = await db.Pets.AsNoTracking()
            .Where(p => petIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.Species, p.Weight, p.SpecialNote })
            .ToListAsync(ct);
        return pets.Select(p => new PetCareInfoDto(p.Id, p.Name, p.Species.ToString(), p.Weight, p.SpecialNote)).ToArray();
    }

    // Tạo truy vấn xác minh thú cưng thuộc đúng khách hàng và cả hai còn hoạt động.
    private IQueryable<Pet> FindActivePair(long customerId, long petId)
        => db.Pets.AsNoTracking().Where(p => p.Id == petId && p.CustomerId == customerId &&
            p.Status == PetStatus.ACTIVE && p.Customer.Status == CustomerStatus.ACTIVE);
}
