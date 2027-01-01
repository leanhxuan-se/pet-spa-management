// Định nghĩa dữ liệu khách gửi lên để được gợi ý dịch vụ.
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Resource.Endpoints.Requests;

// Species để nullable: thiếu trường phải báo lỗi thay vì ngầm hiểu là DOG.
internal sealed record SuggestServicesRequest(string? Description = null, Species? Species = null, decimal? Weight = null);
