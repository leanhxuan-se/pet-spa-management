// Định nghĩa dữ liệu gửi lên khi tạo nhân viên.
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PetSpa.Modules.Operation.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Endpoints.Requests
{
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
}
