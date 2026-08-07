using Auth.Application.DTOs;
using Auth.Application.Interfaces;

namespace Auth.Application.Services;

public class AuthService : IAuthService
{
    private readonly IKeycloakClient _keycloak;

    public AuthService(IKeycloakClient keycloak) => _keycloak = keycloak;

    public Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
        => _keycloak.LoginAsync(request.Username, request.Password, ct);

    public Task<TokenResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default)
        => _keycloak.RefreshAsync(request.RefreshToken, ct);

    public Task RegisterAsync(RegisterRequest request, CancellationToken ct = default)
        => _keycloak.RegisterAsync(request, ct);
}
