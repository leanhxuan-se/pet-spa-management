// Định nghĩa quy tắc kiểm tra tên, trạng thái và mã cấp cha của danh mục.
// Định nghĩa quy tắc kiểm tra dữ liệu ResourceValidation.
using PetSpa.Modules.Resource.Domain.Enums;

namespace PetSpa.Modules.Resource.Application.Validators;

internal static class ResourceValidation
{
    // Kiểm tra tên bắt buộc, độ dài và trạng thái tài nguyên.
    public static Dictionary<string, string[]> NameAndStatus(
        string? name, string field, int maxLength, ResourceStatus status)
    {
        // Tập hợp lỗi tên trống hoặc vượt độ dài cho phép.
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(name))
            errors[field] = ["Tên không được để trống."];
        else if (name.Trim().Length > maxLength)
            errors[field] = [$"Tên không được vượt quá {maxLength} ký tự."];

        // Kiểm tra trạng thái và trả danh sách lỗi theo trường.
        Status(status, errors);
        return errors;
    }

    // Ghi lỗi khi trạng thái nằm ngoài các giá trị được hỗ trợ.
    public static void Status(ResourceStatus status, Dictionary<string, string[]> errors)
    {
        if (!Enum.IsDefined(status))
            errors["Status"] = ["Trạng thái phải là ACTIVE hoặc INACTIVE."];
    }

    // Ghi lỗi khi mã danh mục hoặc dịch vụ cha không lớn hơn 0.
    public static void ParentId(long id, string field, Dictionary<string, string[]> errors)
    {
        if (id <= 0)
            errors[field] = ["Id phải lớn hơn 0."];
    }
}
