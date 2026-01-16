using SocialMedia.Application.Dtos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SocialMedia.Application.ServiceContracts
{
    public interface IKeycloakRepository
    {
        Task<AuthenticatedUserDto> LoginAsync(LoginRequestDto request);
        Task<AuthenticatedUserDto> RegisterAsync(RegisterRequestDto request);
        Task<AuthenticatedUserDto> RefreshTokenAsync(string refreshToken);
        Task<bool> VerifyEmailAsync(string token);
        Task<bool> ResetPasswordAsync(string email, string newPassword);
    }
}
