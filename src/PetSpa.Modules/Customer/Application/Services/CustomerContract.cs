// Xử lý dịch vụ đọc hồ sơ khách hàng và thú cưng cho các module khác.
using PetSpa.Modules.Customer.Application.Abstractions;
using PetSpa.Modules.Customer.Contracts;
using PetSpa.Modules.Customer.Contracts.Dtos;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.SharedKernel.Application.Abstractions;

namespace PetSpa.Modules.Customer.Application.Services;

public class CustomerContract(ICustomerService customerService, IPetServices petServices) : ICustomerContract
{
    // Đọc hồ sơ khách hàng theo mã.
    public async Task<Result<CustomerDto>> GetCustomerByIdAsync(long id, CancellationToken ct)
    {
        var customer = (await customerService.GetByIdAsync(id, ct)).Value;
        return customer is null
            ? Result<CustomerDto>.NotFound($"Customer with id {id} not found")
            : Result<CustomerDto>.Success(new CustomerDto
            {
                Id = customer.Id,
                FullName = customer.FullName,
                Gender = customer.Gender?.ToString(),
                DateOfBirth = customer.DateOfBirth,
                Email = customer.Email,
                Phone = customer.Phone,
                AvtURL = customer.AvtURL,
                Note = customer.Note,
                Status = customer.Status,
                Pets = customer.Pets?.Select(ToPetDto).ToList()
            });
    }

    // Đọc hồ sơ thú cưng theo mã.
    public async Task<Result<PetDto>> GetPetByIdAsync(long id, CancellationToken ct)
    {
        var pet = (await petServices.GetByIdAsync(id, ct)).Value;
        return pet is null
            ? Result<PetDto>.NotFound($"Pet with id {id} not found")
            : Result<PetDto>.Success(ToPetDto(pet));
    }

    // Đọc danh sách thú cưng thuộc khách hàng được chỉ định.
    public async Task<Result<List<PetDto>>> GetPetsByCustomerIdAsync(long id, CancellationToken ct)
    {
        var pets = (await petServices.GetAllByIdAsync(id, ct)).Value;
        return pets is null
            ? Result<List<PetDto>>.NotFound($"Customer with id {id} not found")
            : Result<List<PetDto>>.Success(pets.Select(ToPetDto).ToList());
    }

    // Ánh xạ hồ sơ thú cưng sang dữ liệu chia sẻ giữa các module.
    private static PetDto ToPetDto(PetResponse pet) => new()
    {
        Id = pet.Id,
        CustomerId = pet.CustomersId,
        Name = pet.Name,
        Species = pet.Species.ToString(),
        Weight = (double?)pet.Weight,
        Height = (double?)pet.Height,
        Gender = pet.Gender,
        DateOfBirth = pet.DateOfBirth,
        Status = pet.Status,
        SpecialNote = pet.SpecialNote
    };
}
