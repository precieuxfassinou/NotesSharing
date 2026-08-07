using Auth.Application.DTOs;

namespace Auth.Application.Interfaces;

public interface IKeycloakClient
{
    Task<TokenResponse> LoginAsync(string username, string password, CancellationToken ct = default);
    Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken ct = default);
    Task RegisterAsync(RegisterRequest request, CancellationToken ct = default);
}
