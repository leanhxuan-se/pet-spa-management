// Lưu tùy chọn của dịch vụ theo loài, cân nặng, thời lượng và đơn giá.


using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Domain.Entities
{
    public class ServiceOption
    {
        public long Id { get; set; }
        public long ServiceId { get; set; }
        public Species Species { get; set; }
        public decimal? MinWeight { get; set; }
        public decimal? MaxWeight { get; set; }
        public int DurationMinutes { get; set; }
        public decimal UnitPrice { get; set; }
        public ResourceStatus Status { get; set; } = ResourceStatus.ACTIVE;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        // Thuộc tính điều hướng giữa các bảng của module danh mục dịch vụ.
        public Service Service { get; set; } = null!;
    }
}
