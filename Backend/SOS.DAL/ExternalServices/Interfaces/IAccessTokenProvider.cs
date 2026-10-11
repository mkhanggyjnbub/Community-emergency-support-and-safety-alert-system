namespace SOS.DAL.ExternalServices.Interfaces;

public interface IAccessTokenProvider
{
    IssuedAccessToken Create(
        Guid subjectId,
        string role,
        string loginType,
        string email,
        Guid sessionId);
}

public sealed record IssuedAccessToken(string Value, DateTime ExpiresAt);
