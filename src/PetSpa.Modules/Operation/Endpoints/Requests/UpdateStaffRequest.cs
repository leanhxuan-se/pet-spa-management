// Định nghĩa dữ liệu gửi lên khi cập nhật một phần nhân viên; trường không gửi giữ nguyên, note gửi null để xóa.
using System.Text.Json.Serialization;
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateStaffRequest
    {
        private string? note;

        public string? FullName { get; init; }
        public Gender? Gender { get; init; }
        public DateOnly? DateOfBirth { get; init; }
        public string? Email { get; init; }
        public string? Phone { get; init; }
        public string? Position { get; init; }
        public StaffRole? Role { get; init; }
        public DateOnly? HiredDate { get; init; }
        public string? AvatarUrl { get; init; }
        public StaffStatus? Status { get; init; }

        [JsonIgnore]
        public bool HasNote { get; private init; }

        public string? Note
        {
            get => note;
            // Ghi nhận trường có mặt để phân biệt yêu cầu xóa ghi chú với giữ giá trị cũ.
            init
            {
                note = value;
                HasNote = true;
            }
        }

        // Có ít nhất một trường cần sửa.
        [JsonIgnore]
        public bool HasChanges => FullName is not null || Gender is not null || DateOfBirth is not null ||
            Email is not null || Phone is not null || Position is not null || Role is not null ||
            HiredDate is not null || AvatarUrl is not null || HasNote || Status is not null;
    }
}
