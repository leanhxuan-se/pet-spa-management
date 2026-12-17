// Định nghĩa body của POST /api/service-sessions/{id}/incident: lý do khiến dịch vụ không thể thực hiện (D-24).
namespace PetSpa.Modules.Operation.Endpoints.Requests
{
    internal record ReportIncidentRequest(string? Reason);
}
