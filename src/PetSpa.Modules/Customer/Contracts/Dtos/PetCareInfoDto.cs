// Định nghĩa thông tin chăm sóc thú cưng trả về cho module khác để nhân viên thực hiện dịch vụ đọc.
namespace PetSpa.Modules.Customer.Contracts.Dtos;

public sealed record PetCareInfoDto(
    long PetId,
    string Name,
    string Species,
    decimal? WeightKg,
    string? SpecialNote);
