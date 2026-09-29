namespace SOS.Shared.Constants;

public static class AccountConstants
{
    public const string CustomerUserType = "Customer";
    public const string SupporterUserType = "Supporter";

    public const string DispatcherPosition = "Dispatcher";
    public const string MapModeratorPosition = "MapModerator";
    public const string AdministratorPosition = "Administrator";

    public const string PendingStatus = "pending";
    public const string ActiveStatus = "active";
    public const string SuspendedStatus = "suspended";
    public const string DeletedStatus = "deleted";

    public static bool IsValidStaffPosition(string value) =>
        string.Equals(value, DispatcherPosition, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, MapModeratorPosition, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, AdministratorPosition, StringComparison.OrdinalIgnoreCase);

    public static string NormalizeStaffPosition(string value)
    {
        if (string.Equals(value, DispatcherPosition, StringComparison.OrdinalIgnoreCase))
            return DispatcherPosition;
        if (string.Equals(value, MapModeratorPosition, StringComparison.OrdinalIgnoreCase))
            return MapModeratorPosition;
        if (string.Equals(value, AdministratorPosition, StringComparison.OrdinalIgnoreCase))
            return AdministratorPosition;
        throw new ArgumentException("Unsupported staff position.", nameof(value));
    }

    public static bool IsValidStatus(string value) =>
        string.Equals(value, PendingStatus, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, ActiveStatus, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, SuspendedStatus, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, DeletedStatus, StringComparison.OrdinalIgnoreCase);

    public static string NormalizeStatus(string value)
    {
        if (string.Equals(value, PendingStatus, StringComparison.OrdinalIgnoreCase))
            return PendingStatus;
        if (string.Equals(value, ActiveStatus, StringComparison.OrdinalIgnoreCase))
            return ActiveStatus;
        if (string.Equals(value, SuspendedStatus, StringComparison.OrdinalIgnoreCase))
            return SuspendedStatus;
        if (string.Equals(value, DeletedStatus, StringComparison.OrdinalIgnoreCase))
            return DeletedStatus;
        throw new ArgumentException("Unsupported account status.", nameof(value));
    }
}
