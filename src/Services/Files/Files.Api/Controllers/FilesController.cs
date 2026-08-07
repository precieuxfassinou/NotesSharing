using Files.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Files.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FilesController : ControllerBase
{
    private readonly IFileService _fileService;

    public FilesController(IFileService fileService) => _fileService = fileService;

    [HttpPost("upload")]
    public async Task<IActionResult> Upload(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Aucun fichier fourni." });

        await using var stream = file.OpenReadStream();
        var result = await _fileService.UploadAsync(stream, file.FileName, file.ContentType, file.Length, ct);
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Download(string id, CancellationToken ct)
    {
        var file = await _fileService.DownloadAsync(id, ct);
        if (file is null)
            return NotFound(new { error = "Fichier introuvable." });

        return File(file.Content, file.ContentType, file.FileName);
    }
}
