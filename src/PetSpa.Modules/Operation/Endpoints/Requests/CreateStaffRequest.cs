// Định nghĩa dữ liệu gửi lên khi tạo nhân viên.
using PetSpa.Modules.Operation.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Endpoints.Requests;

internal record CreateStaffRequest(
     string FullName,
     Gender Gender,
     DateOnly? DateOfBirth,
     string Email,
     string Phone,
     string Position,
     StaffRole Role,
     DateOnly? HiredDate,
     string? AvatarUrl,
     string? Note,
     StaffStatus Status
    );
