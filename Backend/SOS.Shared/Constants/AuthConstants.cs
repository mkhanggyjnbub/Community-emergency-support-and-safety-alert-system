namespace SOS.Shared.Constants;

public static class AuthConstants
{
    public const string UserLoginType = "USER";
    public const string StaffLoginType = "STAFF";
    public const string LoginTypeClaim = "login_type";
    public const string AccessTokenPurpose = "ACCESS_TOKEN";
    public const string RefreshTokenPurpose = "REFRESH_TOKEN";

    // Must match ck_app_user user_type / status constraints in the database.
    public const string CustomerUserType = "Customer";
    public const string ActiveStatus = "active";
    public static readonly string[] BlockedStatuses = ["suspended", "deleted", "banned"];
}
