namespace PetSpa.SharedKernel.Domain;

/// <summary>
/// Các hàm tiện ích cho mốc thời gian UTC lưu trong DB.
/// </summary>
public static class UtcTime
{
    // Đưa thời điểm về UTC để so sánh và lưu thống nhất.
    // DateTime có ba loại Kind: Utc (giữ nguyên), Local (đổi từ giờ máy sang UTC),
    // Unspecified (không rõ múi giờ: coi như đã là UTC, chỉ gắn nhãn Utc).
    public static DateTime Normalize(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    // Làm tròn xuống micro giây vì PostgreSQL chỉ lưu tới micro giây (1 micro giây = 10 tick của .NET).
    // Nhờ vậy giá trị trả về cho client trùng với giá trị đọc lại từ DB.
    public static DateTime AtDatabasePrecision(DateTime value) => value.AddTicks(-(value.Ticks % 10));

    // Giờ UTC hiện tại, đã làm tròn theo độ chính xác của DB.
    public static DateTime Now() => AtDatabasePrecision(DateTime.UtcNow);
}
