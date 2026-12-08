// Khai báo các loài thú cưng được hỗ trợ khi cấu hình tùy chọn dịch vụ.
namespace PetSpa.Modules.Resource.Domain.Enums;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<Species>))]
public enum Species
{
    DOG,
    CAT,
    CHICKEN,
    FISH,
    OTHER
}
