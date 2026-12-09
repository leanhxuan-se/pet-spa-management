// Định nghĩa dữ liệu gửi lên khi cập nhật một phần khách hàng; trường không gửi giữ nguyên giá trị.
using System.Text.Json.Serialization;
using PetSpa.Modules.Customer.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Customer.Endpoints.Requests
{
    public record UpdateCustomerRequest
    {
        private string? email;
        private CustomerStatus? status;

        public string? FullName { get; init; }
        public Gender? Gender { get; init; }
        public DateOnly? DateOfBirth { get; init; }
        public string? Phone { get; init; }
        public string? AvatarUrl { get; init; }
        public string? Note { get; init; }

        [JsonIgnore]
        internal bool HasEmail { get; private init; }

        [JsonIgnore]
        internal bool HasStatus { get; private init; }

        public string? Email
        {
            // Đọc email được gửi trong yêu cầu.
            get => email;
            // Ghi nhận trường email có mặt để phân biệt yêu cầu xóa với bỏ qua trường.
            init
            {
                email = value;
                HasEmail = true;
            }
        }

        public CustomerStatus? Status
        {
            // Đọc trạng thái được gửi trong yêu cầu.
            get => status;
            // Ghi nhận trường trạng thái có mặt để kiểm tra quyền cập nhật.
            init
            {
                status = value;
                HasStatus = true;
            }
        }
    }
}
