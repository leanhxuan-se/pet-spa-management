// Lưu hồ sơ liên hệ, trạng thái và các thú cưng của khách hàng.
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Domain.Entities
{
    internal class Customer
    {
        public long Id { get; set; }
        public string FullName { get; set; } = null!;
        public Gender? Gender { get; set; }
        public DateOnly? DateOfBirth { get; set; }
        public string? Email { get; set; }
        public string Phone { get; set; } = null!;
        public string? AvatarUrl { get; set; }
        public string? Note { get; set; }
        public CustomerStatus Status { get; set; }
        public Guid AccessStamp { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        // Thuộc tính điều hướng để đọc các thú cưng thuộc khách hàng.
        public ICollection<Pet> Pets { get; set; } = [];
    }
}
