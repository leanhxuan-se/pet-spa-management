// Định nghĩa thông tin chăm sóc chỉ đọc đi kèm phiên dịch vụ, dành cho nhân viên được giao và quầy.
namespace PetSpa.Modules.Operation.Endpoints.Responses
{
    internal record SessionCareResponse(
        string PetName,
        string Species,
        decimal? WeightKg,
        string ServiceName,
        string? SpecialNote
    );
}
