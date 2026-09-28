using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SOS.BLL.DTOs.Auth;
using SOS.DAL.Entities;
using SOS.DAL.Repositories.Interfaces;
using SOS.BLL.Services.Interfaces;

namespace SOS.BLL.Services.Implementations;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IAuthTokenRepository _authTokenRepository;
    private readonly IConfiguration _configuration;

    public AuthService(
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        IAuthTokenRepository authTokenRepository,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _staffRepository = staffRepository;
        _authTokenRepository = authTokenRepository;
        _configuration = configuration;
    }

    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default)
    {
        if (request.LoginType.ToUpper() == "USER")
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.Email == request.Username, cancellationToken);
            if (user == null)
            {
                throw new Exception("Tài khoản không tồn tại"); 
            }

            if (!VerifyPassword(request.Password, user.PasswordHash))
            {
                throw new Exception("Sai mật khẩu");
            }

            if (user.Status == "Banned") 
            {
                throw new Exception("Tài khoản của bạn đã bị vô hiệu hóa");
            }

            var token = GenerateJwtToken(user.AppUserId, "User", request.LoginType, user.Email, out int expireDays);
            
            var authToken = new AuthToken
            {
                TokenId = Guid.NewGuid(),
                AppUserId = user.AppUserId,
                Purpose = "ACCESS_TOKEN",
                TokenHash = HashToken(token),
                ExpiresAt = DateTime.UtcNow.AddDays(expireDays),
                CreatedAt = DateTime.UtcNow
            };
            await _authTokenRepository.AddAsync(authToken, cancellationToken);
            await _authTokenRepository.SaveChangesAsync(cancellationToken);

            return new LoginResponseDto
            {
                Token = token,
                UserId = user.AppUserId,
                FullName = user.FullName,
                LoginType = request.LoginType
            };
        }
        else if (request.LoginType.ToUpper() == "STAFF")
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.Email == request.Username, cancellationToken);
            if (staff == null)
            {
                throw new Exception("Tài khoản không tồn tại");
            }

            if (!VerifyPassword(request.Password, staff.PasswordHash))
            {
                throw new Exception("Sai mật khẩu");
            }

            if (staff.Status == "Banned")
            {
                throw new Exception("Tài khoản của bạn đã bị vô hiệu hóa");
            }

            var token = GenerateJwtToken(staff.StaffId, staff.Position, request.LoginType, staff.Email, out int expireDays);
            
            var authToken = new AuthToken
            {
                TokenId = Guid.NewGuid(),
                StaffId = staff.StaffId,
                Purpose = "ACCESS_TOKEN",
                TokenHash = HashToken(token),
                ExpiresAt = DateTime.UtcNow.AddDays(expireDays),
                CreatedAt = DateTime.UtcNow
            };
            await _authTokenRepository.AddAsync(authToken, cancellationToken);
            await _authTokenRepository.SaveChangesAsync(cancellationToken);

            return new LoginResponseDto
            {
                Token = token,
                UserId = staff.StaffId,
                FullName = staff.FullName,
                LoginType = request.LoginType
            };
        }

        throw new Exception("Invalid LoginType");
    }

    public async Task<bool> ChangePasswordAsync(Guid userId, string loginType, ChangePasswordRequestDto request, CancellationToken cancellationToken = default)
    {
        if (request.OldPassword == request.NewPassword)
        {
            throw new Exception("Mật khẩu mới không được trùng mật khẩu cũ");
        }

        if (loginType.ToUpper() == "USER")
        {
            var user = await _userRepository.FirstOrDefaultAsync(u => u.AppUserId == userId, cancellationToken);
            if (user == null) throw new Exception("Tài khoản không tồn tại");

            if (!VerifyPassword(request.OldPassword, user.PasswordHash))
            {
                throw new Exception("Mật khẩu hiện tại không chính xác");
            }

            user.PasswordHash = HashPassword(request.NewPassword);
            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync(cancellationToken);
            return true;
        }
        else if (loginType.ToUpper() == "STAFF")
        {
            var staff = await _staffRepository.FirstOrDefaultAsync(s => s.StaffId == userId, cancellationToken);
            if (staff == null) throw new Exception("Tài khoản không tồn tại");

            if (!VerifyPassword(request.OldPassword, staff.PasswordHash))
            {
                throw new Exception("Mật khẩu hiện tại không chính xác");
            }

            staff.PasswordHash = HashPassword(request.NewPassword);
            if (staff.MustChangePassword)
            {
                staff.MustChangePassword = false;
            }
            _staffRepository.Update(staff);
            await _staffRepository.SaveChangesAsync(cancellationToken);
            return true;
        }

        throw new Exception("Invalid LoginType");
    }

    public async Task<LogoutResponseDto> LogoutAsync(LogoutRequestDto request, CancellationToken cancellationToken = default)
    {
        var tokenHash = HashToken(request.Token);
        var authToken = await _authTokenRepository.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        
        if (authToken == null)
        {
            throw new Exception("Invalid token");
        }
        
        if (authToken.UsedAt != null || authToken.ExpiresAt < DateTime.UtcNow)
        {
            return new LogoutResponseDto { Success = true, Message = "Token is already invalid or expired" };
        }
        
        authToken.UsedAt = DateTime.UtcNow;
        _authTokenRepository.Update(authToken);
        await _authTokenRepository.SaveChangesAsync(cancellationToken);
        
        return new LogoutResponseDto { Success = true, Message = "Logout successful" };
    }

    private bool VerifyPassword(string password, string? passwordHash)
    {
        if (string.IsNullOrEmpty(passwordHash)) return false;
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch
        {
            return password == passwordHash;
        }
    }

    private string HashPassword(string password)
    {
        try
        {
            return BCrypt.Net.BCrypt.HashPassword(password);
        }
        catch
        {
            return password; // Fallback for dev without BCrypt
        }
    }

    private string HashToken(string token)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(token);
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToBase64String(hash);
    }

    private string GenerateJwtToken(Guid userId, string role, string loginType, string email, out int expireDays)
    {
        var jwtSettings = _configuration.GetSection("Jwt");
        var secretKey = jwtSettings["Key"] ?? "super-secret-key-for-development-only-please-change-in-production-1234567890!";
        var issuer = jwtSettings["Issuer"] ?? "SOSAPI";
        var audience = jwtSettings["Audience"] ?? "SOSClients";
        expireDays = Convert.ToInt32(jwtSettings["ExpireDays"] ?? "7");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, role),
            new Claim("LoginType", loginType)
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddDays(expireDays),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
