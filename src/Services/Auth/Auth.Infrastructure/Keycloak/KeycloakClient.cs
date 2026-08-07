using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Auth.Application.DTOs;
using Auth.Application.Interfaces;

namespace Auth.Infrastructure.Keycloak;

public class KeycloakClient : IKeycloakClient
{
    private readonly HttpClient _http;
    private readonly KeycloakOptions _options;

    public KeycloakClient(HttpClient http, KeycloakOptions options)
    {
        _http = http;
        _options = options;
    }

    // Échange login/mot de passe contre un token (grant OAuth "password")
    public Task<TokenResponse> LoginAsync(string username, string password, CancellationToken ct = default) =>
        RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["username"] = username,
            ["password"] = password
        }, "Login refusé par Keycloak", ct);

    // Échange un refresh_token contre un nouveau jeu de jetons (grant "refresh_token")
    public Task<TokenResponse> RefreshAsync(string refreshToken, CancellationToken ct = default) =>
        RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["refresh_token"] = refreshToken
        }, "Rafraîchissement refusé par Keycloak", ct);

    private async Task<TokenResponse> RequestTokenAsync(Dictionary<string, string> form, string errorPrefix, CancellationToken ct)
    {
        var url = $"{_options.ServerUrl}/realms/{_options.Realm}/protocol/openid-connect/token";
        using var content = new FormUrlEncodedContent(form);

        var response = await _http.PostAsync(url, content, ct);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"{errorPrefix} ({(int)response.StatusCode}) : {error}");
        }

        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        return new TokenResponse
        {
            AccessToken = root.GetProperty("access_token").GetString()!,
            ExpiresIn = root.GetProperty("expires_in").GetInt32(),
            RefreshToken = root.GetProperty("refresh_token").GetString()!,
            TokenType = root.GetProperty("token_type").GetString()!
        };
    }

    // Crée un utilisateur dans le realm via l'API d'admin de Keycloak
    public async Task RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var adminToken = await GetAdminTokenAsync(ct);

        var url = $"{_options.ServerUrl}/admin/realms/{_options.Realm}/users";

        var payload = new
        {
            username = request.Username,
            email = request.Email,
            firstName = request.FirstName,
            lastName = request.LastName,
            enabled = true,
            emailVerified = true,
            credentials = new[]
            {
                new { type = "password", value = request.Password, temporary = false }
            }
        };

        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var response = await _http.SendAsync(httpRequest, ct);

        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new InvalidOperationException("Un utilisateur avec ce nom ou cet email existe déjà.");

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"Création refusée par Keycloak ({(int)response.StatusCode}) : {error}");
        }
    }

    // Récupère un token d'admin (client admin-cli du realm master) pour appeler l'API d'admin
    private async Task<string> GetAdminTokenAsync(CancellationToken ct)
    {
        var url = $"{_options.ServerUrl}/realms/master/protocol/openid-connect/token";

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = _options.AdminUser,
            ["password"] = _options.AdminPassword
        });

        var response = await _http.PostAsync(url, form, ct);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("access_token").GetString()!;
    }
}
