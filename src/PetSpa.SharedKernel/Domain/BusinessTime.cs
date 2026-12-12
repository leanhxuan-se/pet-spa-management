namespace PetSpa.SharedKernel.Domain;

/// <summary>
/// Giờ nghiệp vụ của spa (giờ Việt Nam, UTC+7, không đổi giờ mùa hè).
/// Ca làm lưu ngày và giờ theo giờ nghiệp vụ; mốc thời điểm (phiên, booking, phân công) lưu UTC.
/// Mọi phép so sánh giữa hai loại phải đổi qua đây (xem D-12).
/// </summary>
public static class BusinessTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);

    // Đổi một mốc UTC sang ngày và giờ nghiệp vụ.
    public static DateTime ToLocal(DateTime utc)
        => DateTime.SpecifyKind(EnsureUtc(utc) + Offset, DateTimeKind.Unspecified);

    public static DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc));

    public static TimeOnly TimeOf(DateTime utc) => TimeOnly.FromDateTime(ToLocal(utc));

    // Đổi ngày và giờ nghiệp vụ (ví dụ của ca làm) sang mốc UTC.
    public static DateTime ToUtc(DateOnly date, TimeOnly time)
        => DateTime.SpecifyKind(date.ToDateTime(time) - Offset, DateTimeKind.Utc);

    // Ngày hôm nay theo giờ nghiệp vụ.
    public static DateOnly Today => DateOf(DateTime.UtcNow);

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
