// Định nghĩa dữ liệu gửi lên khi đăng nhập.
using System.Text.Json.Serialization;

namespace PetSpa.Modules.Auth.Endpoints.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record LoginRequest(string? Phone, string? Password);
