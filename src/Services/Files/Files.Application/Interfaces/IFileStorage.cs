using Files.Application.Models;

namespace Files.Application.Interfaces;

public interface IFileStorage
{
    Task<string> UploadAsync(Stream content, string fileName, string contentType, long size, CancellationToken ct = default);
    Task<FileObject?> DownloadAsync(string fileId, CancellationToken ct = default);
}
