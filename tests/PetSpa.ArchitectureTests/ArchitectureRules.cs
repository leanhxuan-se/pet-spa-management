// Ma trận phụ thuộc cho phép giữa các module (BR-GEN-01, BR-GEN-02): chỉ qua SharedKernel và Contracts.
internal static class ArchitectureRules
{
    public const string ModulePrefix = "PetSpa.Modules.";
    public const string SharedKernel = "PetSpa.SharedKernel";
    public const string Api = "PetSpa.Api";
    public const string Booking = ModulePrefix + "Booking";
    public const string Customer = ModulePrefix + "Customer";
    public const string Operation = ModulePrefix + "Operation";
    public const string Resource = ModulePrefix + "Resource";
    public const string Billing = ModulePrefix + "Billing";
    public const string Auth = ModulePrefix + "Auth";
    public const string BookingStatus = Booking + ".Domain.Enums.BookingStatus";
    public const string BookingDetailStatus = Booking + ".Domain.Enums.BookingDetailStatus";

    public static readonly string[] KnownModules = [Auth, Billing, Booking, Customer, Operation, Resource];

    // Module được tham chiếu project nào.
    public static bool CanReference(string from, string to) => (from, to) switch
    {
        (SharedKernel, _) => false,
        (_, SharedKernel) => true,
        (Booking, Customer or Resource) => true,
        (Billing, Booking or Resource) => true,
        (Operation, Booking or Billing or Resource) => true,
        _ => false
    };

    // Module được dùng kiểu nào của module khác: chỉ Contracts, trừ hai enum trạng thái Booking cho Operation.
    public static bool CanUseType(string from, string to, string type) => CanReference(from, to) &&
        (to == SharedKernel || type.StartsWith(to + ".Contracts.", StringComparison.Ordinal) ||
         (from == Operation && to == Booking && type is BookingStatus or BookingDetailStatus));
}
