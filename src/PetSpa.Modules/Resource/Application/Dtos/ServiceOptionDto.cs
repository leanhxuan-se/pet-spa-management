// Định nghĩa dữ liệu tùy chọn dịch vụ trả về cho bên gọi.
using PetSpa.Modules.Resource.Domain.Enums;
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Application.Dtos;

internal record ServiceOptionDto(
    long Id,
    long ServiceId,
    Species Species,
    decimal? MinWeight,
    decimal? MaxWeight,
    int DurationMinutes,
    decimal UnitPrice,
    ResourceStatus Status);
