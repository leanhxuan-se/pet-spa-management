// Lưu hồ sơ thú cưng, chủ nuôi, đặc điểm và ghi chú chăm sóc.
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Domain.Entities;

internal class Pet
{
    // Độ dài tối đa của tên thú cưng, dùng chung cho validator và cấu hình cột.
    public const int NameMaxLength = 100;

    public long Id { get; set; }

    public long CustomerId { get; set; }
    // Thuộc tính điều hướng để đọc chủ nuôi từ thú cưng (quan hệ 1 khách : N thú cưng), không tạo thêm cột.
    public Customer Customer { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public Species Species { get; set; }
    public decimal? Weight { get; set; }
    public decimal? Height { get; set; }
    public Gender? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public PetStatus Status { get; set; }
    public string? SpecialNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
