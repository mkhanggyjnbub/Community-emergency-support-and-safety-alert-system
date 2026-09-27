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
    private readonly IConfiguration _configuration;

    public AuthService(
        IUserRepository userRepository,
        IStaffRepository staffRepository,
        IConfiguration configuration)
    {
        _userRepository = userRepository;
        _staffRepository = staffRepository;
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

            var token = GenerateJwtToken(user.AppUserId, "User", request.LoginType, user.Email);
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

            var token = GenerateJwtToken(staff.StaffId, staff.Position, request.LoginType, staff.Email);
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

    private string GenerateJwtToken(Guid userId, string role, string loginType, string email)
    {
        var jwtSettings = _configuration.GetSection("Jwt");
        var secretKey = jwtSettings["Key"] ?? "super-secret-key-for-development-only-please-change-in-production-1234567890!";
        var issuer = jwtSettings["Issuer"] ?? "SOSAPI";
        var audience = jwtSettings["Audience"] ?? "SOSClients";
        var expireDays = Convert.ToInt32(jwtSettings["ExpireDays"] ?? "7");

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
