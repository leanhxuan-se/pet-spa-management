// Phân trang danh sách bằng cursor mờ: client chỉ gửi lại nextCursor của trang trước, không tự tạo cursor.
// Cursor mã hóa vị trí trong thứ tự sắp xếp của danh sách, nên giữ được thứ tự theo tên mà các danh sách đang dùng.
using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace PetSpa.SharedKernel.Http;

// Một trang kết quả; NextCursor null nghĩa là đã hết dữ liệu.
public sealed record CursorPage<T>(IReadOnlyList<T> Items, string? NextCursor);

// Vị trí và kích thước trang đã kiểm tra; đọc thêm một phần tử để biết còn trang sau hay không.
public readonly record struct PageWindow(int Skip, int Size)
{
    public int Take => Size + 1;
}

public static class CursorPaging
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;
    private const string Prefix = "offset:";

    // Kiểm tra cursor và kích thước trang; trả lỗi theo trường "cursor" và "pageSize".
    public static bool TryReadWindow(
        string? cursor, int? pageSize, out PageWindow window, out Dictionary<string, string[]> errors)
    {
        errors = [];
        var size = pageSize ?? DefaultPageSize;
        if (size is < 1 or > MaxPageSize)
            errors["pageSize"] = [$"Kích thước trang phải từ 1 đến {MaxPageSize}."];

        var skip = 0;
        if (cursor is not null && !TryDecode(cursor, out skip))
            errors["cursor"] = ["Cursor không hợp lệ."];

        window = new PageWindow(skip, size);
        return errors.Count == 0;
    }

    // Áp dụng cửa sổ trang lên truy vấn đã sắp xếp; null nghĩa là đọc toàn bộ.
    public static IQueryable<T> ApplyWindow<T>(this IQueryable<T> orderedQuery, PageWindow? window)
        => window is { } w ? orderedQuery.Skip(w.Skip).Take(w.Take) : orderedQuery;

    // Cắt phần tử đọc thêm và tạo cursor cho trang sau nếu còn dữ liệu.
    public static CursorPage<T> ToPage<T>(IReadOnlyList<T> fetched, PageWindow window)
        => fetched.Count > window.Size
            ? new CursorPage<T>(fetched.Take(window.Size).ToList(), Encode(window.Skip + window.Size))
            : new CursorPage<T>(fetched, null);

    private static string Encode(int skip)
        => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(Prefix + skip.ToString(CultureInfo.InvariantCulture)));

    private static bool TryDecode(string cursor, out int skip)
    {
        skip = 0;
        if (cursor.Length is 0 or > 64 || !Base64Url.IsValid(cursor))
            return false;

        var text = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(cursor));
        return text.StartsWith(Prefix, StringComparison.Ordinal) &&
            int.TryParse(text.AsSpan(Prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out skip);
    }
}
