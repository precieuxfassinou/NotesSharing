using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.JSInterop;

namespace WebApp.Services;

// Appelle l'API Gateway. Gère le jeton d'accès + son rafraîchissement automatique via le refresh token.
public class ApiClient
{
    private const string TokenKey = "cahier_token";
    private const string RefreshKey = "cahier_refresh";

    private readonly HttpClient _http;
    private readonly IJSRuntime _js;

    public string? Token { get; private set; }
    private string? _refreshToken;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    public string? Username { get; private set; }
    public Guid AuthorId { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrEmpty(Token);

    public ApiClient(IHttpClientFactory factory, IJSRuntime js)
    {
        _http = factory.CreateClient("gateway");
        _js = js;
    }

    // --- Auth ---

    public async Task<bool> LoginAsync(string username, string password)
    {
        var response = await _http.PostAsJsonAsync("/api/auth/login", new { username, password });
        if (!response.IsSuccessStatusCode)
            return false;

        var set = await response.Content.ReadFromJsonAsync<TokenSet>();
        if (set is null || string.IsNullOrEmpty(set.AccessToken))
            return false;

        SetTokens(set.AccessToken, set.RefreshToken);
        await PersistAsync();
        return true;
    }

    // Restaure la session depuis sessionStorage (survit à un F5)
    public async Task TryRestoreAsync()
    {
        if (IsAuthenticated)
            return;
        var access = await _js.InvokeAsync<string?>("sessionStorage.getItem", TokenKey);
        var refresh = await _js.InvokeAsync<string?>("sessionStorage.getItem", RefreshKey);
        if (!string.IsNullOrEmpty(access))
            SetTokens(access, refresh);
    }

    public async Task LogoutAsync()
    {
        Token = null;
        _refreshToken = null;
        Username = null;
        AuthorId = Guid.Empty;
        _expiresAt = DateTimeOffset.MinValue;
        await _js.InvokeVoidAsync("sessionStorage.removeItem", TokenKey);
        await _js.InvokeVoidAsync("sessionStorage.removeItem", RefreshKey);
    }

    // Garantit un jeton valide avant chaque appel : rafraîchit s'il expire (marge 30 s).
    private async Task<bool> EnsureValidTokenAsync()
    {
        if (!IsAuthenticated)
            return false;
        if (DateTimeOffset.UtcNow < _expiresAt.AddSeconds(-30))
            return true;
        return await RefreshAsync();
    }

    private async Task<bool> RefreshAsync()
    {
        if (string.IsNullOrEmpty(_refreshToken))
        {
            await LogoutAsync();
            return false;
        }

        try
        {
            var response = await _http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = _refreshToken });
            if (!response.IsSuccessStatusCode)
            {
                await LogoutAsync();
                return false;
            }

            var set = await response.Content.ReadFromJsonAsync<TokenSet>();
            if (set is null || string.IsNullOrEmpty(set.AccessToken))
            {
                await LogoutAsync();
                return false;
            }

            SetTokens(set.AccessToken, set.RefreshToken);
            await PersistAsync();
            return true;
        }
        catch
        {
            await LogoutAsync();
            return false;
        }
    }

    private void SetTokens(string access, string? refresh)
    {
        Token = access;
        _refreshToken = refresh;
        _expiresAt = ExpiryFromToken(access);
        AuthorId = Guid.TryParse(ReadClaim(access, "sub"), out var g) ? g : Guid.Empty;
        Username = ReadClaim(access, "preferred_username");
    }

    private async Task PersistAsync()
    {
        await _js.InvokeVoidAsync("sessionStorage.setItem", TokenKey, Token);
        if (!string.IsNullOrEmpty(_refreshToken))
            await _js.InvokeVoidAsync("sessionStorage.setItem", RefreshKey, _refreshToken);
    }

    // --- Notes ---

    public async Task<List<NoteDto>> GetNotesAsync()
    {
        if (!await EnsureValidTokenAsync())
            return new();
        using var request = Authorized(HttpMethod.Get, "/api/notes");
        var response = await _http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            return new();
        return await response.Content.ReadFromJsonAsync<List<NoteDto>>() ?? new();
    }

    public async Task<bool> CreateNoteAsync(string title, string subject, string description, string? fileId)
    {
        if (!await EnsureValidTokenAsync())
            return false;
        using var request = Authorized(HttpMethod.Post, "/api/notes");
        request.Content = JsonContent.Create(new { title, subject, description, authorId = AuthorId, fileId });
        var response = await _http.SendAsync(request);
        return response.IsSuccessStatusCode;
    }

    // --- Files (fiches de cours) ---

    public async Task<string?> UploadFileAsync(Stream content, string fileName, string contentType)
    {
        if (!await EnsureValidTokenAsync())
            return null;

        using var form = new MultipartFormDataContent();
        var fileContent = new StreamContent(content);
        fileContent.Headers.ContentType =
            new MediaTypeHeaderValue(string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        form.Add(fileContent, "file", fileName);

        using var request = Authorized(HttpMethod.Post, "/api/files/upload");
        request.Content = form;

        var response = await _http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            return null;

        var result = await response.Content.ReadFromJsonAsync<UploadResponse>();
        return result?.FileId;
    }

    public async Task<FileDownload?> DownloadFileAsync(string fileId)
    {
        if (!await EnsureValidTokenAsync())
            return null;

        using var request = Authorized(HttpMethod.Get, $"/api/files/{fileId}");
        var response = await _http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            return null;

        var bytes = await response.Content.ReadAsByteArrayAsync();
        var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";
        var name = response.Content.Headers.ContentDisposition?.FileNameStar
                   ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                   ?? fileId;
        return new FileDownload(bytes, contentType, name);
    }

    // --- Helpers ---

    private HttpRequestMessage Authorized(HttpMethod method, string url)
    {
        var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrEmpty(Token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        return request;
    }

    private static DateTimeOffset ExpiryFromToken(string jwt)
    {
        var exp = ReadClaimRaw(jwt, "exp");
        if (exp.HasValue && exp.Value.TryGetInt64(out var sec))
            return DateTimeOffset.FromUnixTimeSeconds(sec);
        return DateTimeOffset.UtcNow.AddMinutes(1);
    }

    private static string? ReadClaim(string jwt, string claim)
    {
        var v = ReadClaimRaw(jwt, claim);
        return v?.ValueKind == JsonValueKind.String ? v.Value.GetString() : null;
    }

    private static JsonElement? ReadClaimRaw(string jwt, string claim)
    {
        try
        {
            var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
            payload += (payload.Length % 4) switch { 2 => "==", 3 => "=", _ => "" };
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty(claim, out var v) ? v.Clone() : null;
        }
        catch
        {
            return null;
        }
    }

    private record TokenSet(string AccessToken, string RefreshToken);
    private record UploadResponse(string FileId, string FileName, long Size);

    public record NoteDto(Guid Id, string Title, string Subject, string Description, Guid AuthorId, DateTime CreatedAt, string? FileId);
    public record FileDownload(byte[] Bytes, string ContentType, string FileName);
}
