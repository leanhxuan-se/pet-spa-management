// Định nghĩa yêu cầu sửa hoặc xóa ghi chú đặc biệt của thú cưng.
using System.Text.Json.Serialization;

namespace PetSpa.Modules.Customer.Endpoints.Requests;

public sealed record UpdatePetSpecialNoteRequest([property: JsonRequired] string? SpecialNote);
