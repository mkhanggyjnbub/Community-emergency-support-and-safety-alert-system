using System.Threading;
using System.Threading.Tasks;
using SOS.BLL.DTOs.Auth;

namespace SOS.BLL.Services.Interfaces;

public interface IAuthService
{
    Task<LoginResponseDto> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default);
}
