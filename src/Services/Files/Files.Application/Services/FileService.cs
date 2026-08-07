using Files.Application.DTOs;
using Files.Application.Interfaces;
using Files.Application.Models;

namespace Files.Application.Services;

public class FileService : IFileService
{
    private readonly IFileStorage _storage;

    public FileService(IFileStorage storage) => _storage = storage;

    public async Task<UploadResult> UploadAsync(Stream content, string fileName, string contentType, long size, CancellationToken ct = default)
    {
        var id = await _storage.UploadAsync(content, fileName, contentType, size, ct);
        return new UploadResult { FileId = id, FileName = fileName, Size = size };
    }

    public Task<FileObject?> DownloadAsync(string fileId, CancellationToken ct = default)
        => _storage.DownloadAsync(fileId, ct);
}
