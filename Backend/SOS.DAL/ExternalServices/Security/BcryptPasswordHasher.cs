using SOS.DAL.ExternalServices.Interfaces;

namespace SOS.DAL.ExternalServices.Security;

public sealed class BcryptPasswordHasher : IPasswordHasher
{
    public bool Verify(string password, string? passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash)) return false;

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
}
