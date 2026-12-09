// Định nghĩa dữ liệu gửi lên khi cập nhật một phần thú cưng, gồm cả ghi chú đặc biệt; trường không gửi giữ nguyên giá trị.
using System.Text.Json.Serialization;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Endpoints.Requests
{
    public record UpdatePetRequest
    {
        private string? specialNote;

        public string? Name { get; init; }
        public Species? Species { get; init; }
        public Gender? Gender { get; init; }
        public decimal? Weight { get; init; }
        public decimal? Height { get; init; }
        public DateOnly? DateOfBirth { get; init; }
        public PetStatus? Status { get; init; }

        [JsonIgnore]
        internal bool HasSpecialNote { get; private init; }

        public string? SpecialNote
        {
            // Đọc ghi chú đặc biệt được gửi trong yêu cầu.
            get => specialNote;
            // Ghi nhận trường có mặt để phân biệt yêu cầu xóa ghi chú với giữ giá trị cũ.
            init
            {
                specialNote = value;
                HasSpecialNote = true;
            }
        }
    }
}
