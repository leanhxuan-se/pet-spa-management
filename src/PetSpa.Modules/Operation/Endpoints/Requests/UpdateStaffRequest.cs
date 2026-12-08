// Định nghĩa dữ liệu gửi lên khi cập nhật nhân viên.
using PetSpa.Modules.Operation.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record UpdateStaffRequest(
         string? FullName,
         Gender? Gender,
         DateOnly? DateOfBirth,
         string? Email,
         string? Phone,
         string? Position,
         StaffRole? Role,
         DateOnly? HiredDate,
         string? AvatarUrl,
         string? Note,
         StaffStatus? Status
        );
}
