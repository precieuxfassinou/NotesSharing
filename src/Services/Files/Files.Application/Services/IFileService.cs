using Files.Application.DTOs;
using Files.Application.Models;

namespace Files.Application.Services;

public interface IFileService
{
    Task<UploadResult> UploadAsync(Stream content, string fileName, string contentType, long size, CancellationToken ct = default);
    Task<FileObject?> DownloadAsync(string fileId, CancellationToken ct = default);
}
