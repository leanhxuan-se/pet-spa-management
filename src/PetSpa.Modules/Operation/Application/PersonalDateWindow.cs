// Khoảng ngày (giờ Việt Nam) dùng cho các danh sách cá nhân /api/me, để không trả toàn bộ lịch sử (D-18).
using PetSpa.SharedKernel.Domain;

namespace PetSpa.Modules.Operation.Application;

internal readonly record struct PersonalDateWindow(DateOnly From, DateOnly To)
{
    public const int DefaultPastDays = 7;
    public const int DefaultFutureDays = 30;
    public const int MaxDays = 92;

    // Mốc UTC của đầu ngày From và đầu ngày sau To.
    public DateTime StartUtc => BusinessTime.ToUtc(From, TimeOnly.MinValue);
    public DateTime EndUtc => BusinessTime.ToUtc(To.AddDays(1), TimeOnly.MinValue);

    // Bỏ trống cả hai thì lấy quanh hôm nay; gửi một đầu thì đầu kia cách một khoảng bằng mặc định.
    public static bool TryRead(DateOnly? from, DateOnly? to, DateOnly today,
        out PersonalDateWindow window, out Dictionary<string, string[]> errors)
    {
        window = default;
        errors = [];
        // Chặn ngày ngoài khoảng hợp lý để phép cộng ngày và đổi UTC không tràn.
        if (from is { Year: < 2000 or > 2200 })
            errors["from"] = ["Ngày bắt đầu không hợp lệ."];
        if (to is { Year: < 2000 or > 2200 })
            errors["to"] = ["Ngày kết thúc không hợp lệ."];
        if (errors.Count > 0)
            return false;

        const int defaultSpan = DefaultPastDays + DefaultFutureDays;
        var start = from ?? to?.AddDays(-defaultSpan) ?? today.AddDays(-DefaultPastDays);
        var end = to ?? from?.AddDays(defaultSpan) ?? today.AddDays(DefaultFutureDays);
        if (end < start)
            errors["to"] = ["Ngày kết thúc không được trước ngày bắt đầu."];
        else if (end.DayNumber - start.DayNumber >= MaxDays)
            errors["to"] = [$"Khoảng ngày tối đa {MaxDays} ngày."];

        window = new PersonalDateWindow(start, end);
        return errors.Count == 0;
    }
}
