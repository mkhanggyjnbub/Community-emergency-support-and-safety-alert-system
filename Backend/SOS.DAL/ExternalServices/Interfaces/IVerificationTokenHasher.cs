namespace SOS.DAL.ExternalServices.Interfaces;

public interface IVerificationTokenHasher
{
    string HashOtp(Guid tokenId, string purpose, string code);
    string HashRandomToken(string token);
    bool VerifyOtp(Guid tokenId, string purpose, string code, string expectedHash);
}
