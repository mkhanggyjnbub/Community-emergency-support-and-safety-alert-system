namespace SOS.Shared.Constants;

public static class AuthConstants
{
    public const string UserLoginType = "USER";
    public const string StaffLoginType = "STAFF";
    public const string LoginTypeClaim = "login_type";
    public const string SessionIdClaim = "sid";
    public const string EmailVerificationPurpose = "email_verification";
    public const string OtpPurpose = "otp";
    public const string PasswordResetPurpose = "password_reset";
    public const string EvidenceRecoveryPurpose = "evidence_recovery";
    public const string EvidenceAccessApprovalPurpose = "evidence_access_approval";
    public const string PendingStatus = "pending";

    // Must match ck_app_user user_type / status constraints in the database.
    public const string CustomerUserType = "Customer";
    public const string ActiveStatus = "active";
    public static readonly string[] BlockedStatuses = ["suspended", "deleted", "banned"];
}
