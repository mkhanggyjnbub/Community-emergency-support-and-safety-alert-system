namespace SOS.BLL.DTOs.Auth;

public sealed record DeviceLoginVerification(Guid AccountId, string VerificationToken, DateTime ExpiresAt);

public sealed record DeviceLoginProof(Guid AccountId, string VerificationToken, string? Otp = null);

public sealed record PendingDeviceLogin(Guid Id, string DeviceName, DateTime ExpiresAt);

public sealed record DeviceLoginDecision(Guid Id, bool Approved);
