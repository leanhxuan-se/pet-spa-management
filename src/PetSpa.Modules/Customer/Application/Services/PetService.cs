// Xử lý tra cứu và cập nhật hồ sơ thú cưng.
using Mapster;
using Microsoft.EntityFrameworkCore;
using PetSpa.Modules.Customer.Domain.Entities;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.Modules.Customer.Endpoints.Requests;
using PetSpa.Modules.Customer.Endpoints.Responses;
using PetSpa.Modules.Customer.Infrastructure.Persistence;
using PetSpa.SharedKernel.Application.Abstractions;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Application.Abstractions
{
    internal class PetServices(
        CustomerDbContext db): IPetServices
    {
        // Đọc hồ sơ thú cưng theo mã và trả phản hồi tương ứng.
        public async Task<Result<PetResponse>> GetByIdAsync(long petId, CancellationToken ct)
        {
            // 1. Lấy thông tin thú cưng từ cơ sở dữ liệu.
            var pet = await db.Pets
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == petId, ct);
            if (pet is null)
            {
                return Result<PetResponse>.NotFound($"Pet with id {petId} not found");
            }
            // 2. Chuyển dữ liệu sang dạng trả về.
            var petResponse = pet.Adapt<PetResponse>();
            // 3. Trả kết quả xử lý.
            return Result<PetResponse>.Success(petResponse);
        }
        // Đọc danh sách thú cưng theo mã khách hàng và phân biệt hồ sơ khách hàng không tồn tại.
        public async Task<Result<List<PetResponse>>> GetAllByIdAsync(long id, CancellationToken ct)
        {
            // 1. Lấy thông tin thú cưng từ cơ sở dữ liệu.
            var pets = await db.Customers.AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => c.Pets.OrderBy(p => p.Id).ToList())
                .SingleOrDefaultAsync(ct);
            if (pets is null)
                return Result<List<PetResponse>>.NotFound($"Customer with id {id} not found");

            // 2. Chuyển dữ liệu sang dạng trả về.
            var petResponse = pets.Adapt<List<PetResponse>>();

            // 3. Trả kết quả xử lý.
            return Result<List<PetResponse>>.Success(petResponse);
        }
        // Tạo hồ sơ thú cưng cho chủ nuôi đang hoạt động.
        public async Task<Result<PetResponse>> CreateAsync(long customerId, CreatePetRequest req, CancellationToken ct)
        {
            // Dữ liệu đầu vào đã được kiểm tra ở endpoint bằng CreatePetRequestValidator.
            // 1. Chủ nuôi phải tồn tại và đang hoạt động.
            var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == customerId, ct);

            if (customer is null)
            {
                return Result<PetResponse>.NotFound($"Customer with id {customerId} not found");
            }

            if (customer.Status != CustomerStatus.ACTIVE)
            {
                return Result<PetResponse>.UnActive("CustomerInactive", $"Customer with id {customerId} is inactive");
            }

            // 2. Tạo thông tin thú cưng mới.
            var pet = new Pet
            {
                CustomerId = customerId,
                Name = req.Name.Trim(),
                Species = req.Species!.Value,
                Gender = req.Gender,
                Weight = req.Weight,
                Height = req.Height,
                DateOfBirth = req.DateOfBirth,
                SpecialNote = req.SpecialNote,
                Status = req.Status
            };

            // 3. Thêm vào DbContext rồi lưu xuống DB.
            db.Pets.Add(pet);
            await db.SaveChangesAsync(ct);

            // 4. Chuyển dữ liệu sang dạng trả về (Mapster chép các thuộc tính cùng tên).
            var petResponse = pet.Adapt<PetResponse>();
            return Result<PetResponse>.Success(petResponse);
        }

        // Cập nhật các trường được gửi của hồ sơ thú cưng.
        public async Task<Result<PetResponse>> UpdateAsync(long petId, UpdatePetRequest req, CancellationToken ct)
        {
            // Dữ liệu đầu vào đã được kiểm tra ở endpoint bằng UpdatePetRequestValidator.
            // 1. Lấy thông tin thú cưng từ cơ sở dữ liệu.
            var pet = await db.Pets.SingleOrDefaultAsync(p => p.Id == petId, ct);
            if (pet is null)
            {
                return Result<PetResponse>.NotFound($"Pet with id {petId} not found");
            }

            // 2. Không sửa ghi chú chăm sóc cho thú cưng đã (hoặc đang được chuyển sang) INACTIVE.
            var petIsOrBecomesInactive = pet.Status == PetStatus.INACTIVE || req.Status == PetStatus.INACTIVE;
            if (req.HasSpecialNote && petIsOrBecomesInactive)
            {
                return Result<PetResponse>.UnActive("PetInactive", $"Pet with id {petId} is inactive");
            }

            // 3. Cập nhật các trường được gửi; trường không gửi (null) giữ nguyên.
            pet.Name = req.Name?.Trim() ?? pet.Name;
            pet.Species = req.Species ?? pet.Species;
            pet.Gender = req.Gender ?? pet.Gender;
            pet.Weight = req.Weight ?? pet.Weight;
            pet.Height = req.Height ?? pet.Height;
            pet.DateOfBirth = req.DateOfBirth ?? pet.DateOfBirth;
            if (req.HasSpecialNote)
                pet.SpecialNote = req.SpecialNote;
            pet.Status = req.Status ?? pet.Status;
            pet.UpdatedAt = DateTime.UtcNow;

            // 4. Lưu các thay đổi.
            await db.SaveChangesAsync(ct);

            // 5. Chuyển dữ liệu sang dạng trả về.
            var petResponse = pet.Adapt<PetResponse>();
            return Result<PetResponse>.Success(petResponse);
        }
    }
}
