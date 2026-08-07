using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.JSInterop;

namespace WebApp.Services;

// Appelle l'API Gateway. Scoped ; le token est persisté dans sessionStorage pour survivre à un F5.
public class ApiClient
{
    private const string TokenKey = "cahier_token";

    private readonly HttpClient _http;
    private readonly IJSRuntime _js;

    public string? Token { get; private set; }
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

        var payload = await response.Content.ReadFromJsonAsync<LoginResponse>();
        if (payload is null || string.IsNullOrEmpty(payload.AccessToken))
            return false;

        SetToken(payload.AccessToken);
        await _js.InvokeVoidAsync("sessionStorage.setItem", TokenKey, payload.AccessToken);
        return true;
    }

    // Restaure la session depuis sessionStorage (survit à un rafraîchissement de page)
    public async Task TryRestoreAsync()
    {
        if (IsAuthenticated)
            return;
        var token = await _js.InvokeAsync<string?>("sessionStorage.getItem", TokenKey);
        if (!string.IsNullOrEmpty(token))
            SetToken(token);
    }

    public async Task LogoutAsync()
    {
        Token = null;
        Username = null;
        AuthorId = Guid.Empty;
        await _js.InvokeVoidAsync("sessionStorage.removeItem", TokenKey);
    }

    private void SetToken(string token)
    {
        Token = token;
        AuthorId = Guid.TryParse(ReadClaim(token, "sub"), out var g) ? g : Guid.Empty;
        Username = ReadClaim(token, "preferred_username");
    }

    // --- Notes ---

    public async Task<List<NoteDto>> GetNotesAsync()
    {
        using var request = Authorized(HttpMethod.Get, "/api/notes");
        var response = await _http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
            return new();
        return await response.Content.ReadFromJsonAsync<List<NoteDto>>() ?? new();
    }

    public async Task<bool> CreateNoteAsync(string title, string subject, string description, string? fileId)
    {
        using var request = Authorized(HttpMethod.Post, "/api/notes");
        request.Content = JsonContent.Create(new { title, subject, description, authorId = AuthorId, fileId });
        var response = await _http.SendAsync(request);
        return response.IsSuccessStatusCode;
    }

    // --- Files (fiches de cours) ---

    public async Task<string?> UploadFileAsync(Stream content, string fileName, string contentType)
    {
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

    private static string? ReadClaim(string jwt, string claim)
    {
        try
        {
            var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
            payload += (payload.Length % 4) switch { 2 => "==", 3 => "=", _ => "" };
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty(claim, out var v) ? v.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    private record LoginResponse(string AccessToken);
    private record UploadResponse(string FileId, string FileName, long Size);

    public record NoteDto(Guid Id, string Title, string Subject, string Description, Guid AuthorId, DateTime CreatedAt, string? FileId);
    public record FileDownload(byte[] Bytes, string ContentType, string FileName);
}
