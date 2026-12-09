// Định nghĩa dữ liệu gửi lên khi tạo thú cưng.
using System.Text.Json.Serialization;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Endpoints.Requests
{
    public record CreatePetRequest
    {
        private string? specialNote;

        public long CustomerId { get; init; }
        public string Name { get; init; } = string.Empty;
        public Species? Species { get; init; }
        public Gender? Gender { get; init; }
        public decimal? Weight { get; init; }
        public decimal? Height { get; init; }
        public DateOnly? DateOfBirth { get; init; }
        public PetStatus Status { get; init; } = PetStatus.ACTIVE;

        [JsonIgnore]
        internal bool HasSpecialNote { get; private init; }

        public string? SpecialNote
        {
            // Đọc ghi chú đặc biệt được gửi trong yêu cầu.
            get => specialNote;
            // Ghi nhận trường có mặt để kiểm tra quyền ghi kể cả khi giá trị là null (BR-CUS-08).
            init
            {
                specialNote = value;
                HasSpecialNote = true;
            }
        }
    }
}
