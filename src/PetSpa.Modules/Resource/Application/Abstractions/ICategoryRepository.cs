// Khai báo các thao tác truy vấn và ghi dữ liệu danh mục dịch vụ mà tầng nghiệp vụ sử dụng.
using PetSpa.Modules.Resource.Domain.Entities;
using PetSpa.SharedKernel.Http;

namespace PetSpa.Modules.Resource.Application.Abstractions;

internal interface ICategoryRepository
{
    // Đọc danh sách danh mục dịch vụ.
    Task<IReadOnlyList<Category>> ListAsync(CancellationToken ct, PageWindow? window = null);
    // Đọc danh mục dịch vụ theo mã và trả kết quả tìm thấy.
    Task<Category?> GetByIdAsync(long id, CancellationToken ct);
    // Kiểm tra cả bản ghi ngừng hoạt động vì chỉ mục duy nhất áp dụng cho toàn bảng.
    Task<bool> NameExistsAsync(string name, long? exceptId, CancellationToken ct);
    // Đưa bản ghi mới vào danh sách chờ lưu.
    void Add(Category category);
    // Trả false khi tên danh mục vi phạm ràng buộc duy nhất.
    Task<bool> TrySaveChangesAsync(CancellationToken ct);
}
