// Loài thú cưng dùng chung cho hồ sơ thú cưng (Customer) và tùy chọn dịch vụ (Resource); lưu dạng chuỗi trong database.
using System.Text.Json.Serialization;

namespace PetSpa.SharedKernel.Domain;

[JsonConverter(typeof(JsonStringEnumConverter<Species>))]
public enum Species
{
    DOG,
    CAT,
    CHICKEN,
    FISH,
    OTHER
}
