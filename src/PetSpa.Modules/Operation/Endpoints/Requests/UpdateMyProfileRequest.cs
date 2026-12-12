// Định nghĩa dữ liệu nhân sự tự sửa hồ sơ của mình; không có role, status, chức vụ, ngày vào làm hay ghi chú nội bộ.
// Trường ngoài hợp đồng bị từ chối (400) nhờ UnmappedMemberHandling.Disallow.
using PetSpa.SharedKernel.Domain;
using System.Text.Json.Serialization;

namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateMyProfileRequest
    {
        public string? FullName { get; init; }
        public Gender? Gender { get; init; }
        public DateOnly? DateOfBirth { get; init; }
        public string? Email { get; init; }
        public string? Phone { get; init; }
        public string? AvatarUrl { get; init; }

        // Có ít nhất một trường cần sửa.
        [JsonIgnore]
        public bool HasChanges => FullName is not null || Gender is not null || DateOfBirth is not null ||
            Email is not null || Phone is not null || AvatarUrl is not null;
    }
}
