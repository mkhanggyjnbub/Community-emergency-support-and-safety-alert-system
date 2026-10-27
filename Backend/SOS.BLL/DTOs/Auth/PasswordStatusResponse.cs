namespace SOS.BLL.DTOs.Auth;

public sealed record PasswordStatusResponse(bool HasPassword, bool IsGoogleLinked);
