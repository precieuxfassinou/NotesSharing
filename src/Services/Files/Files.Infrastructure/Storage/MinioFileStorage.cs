using Files.Application.Interfaces;
using Files.Application.Models;
using Minio;
using Minio.DataModel;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace Files.Infrastructure.Storage;

public class MinioFileStorage : IFileStorage
{
    private readonly IMinioClient _client;
    private readonly MinioOptions _options;

    public MinioFileStorage(IMinioClient client, MinioOptions options)
    {
        _client = client;
        _options = options;
    }

    public async Task<string> UploadAsync(Stream content, string fileName, string contentType, long size, CancellationToken ct = default)
    {
        await EnsureBucketAsync(ct);

        var objectId = Guid.NewGuid().ToString("N");

        var args = new PutObjectArgs()
            .WithBucket(_options.Bucket)
            .WithObject(objectId)
            .WithStreamData(content)
            .WithObjectSize(size)
            .WithContentType(string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType)
            .WithHeaders(new Dictionary<string, string> { ["x-amz-meta-filename"] = fileName });

        await _client.PutObjectAsync(args, ct);
        return objectId;
    }

    public async Task<FileObject?> DownloadAsync(string fileId, CancellationToken ct = default)
    {
        ObjectStat stat;
        try
        {
            stat = await _client.StatObjectAsync(
                new StatObjectArgs().WithBucket(_options.Bucket).WithObject(fileId), ct);
        }
        catch (ObjectNotFoundException)
        {
            return null;
        }

        using var ms = new MemoryStream();
        await _client.GetObjectAsync(
            new GetObjectArgs()
                .WithBucket(_options.Bucket)
                .WithObject(fileId)
                .WithCallbackStream(async (stream, cancellationToken) =>
                    await stream.CopyToAsync(ms, cancellationToken)), ct);

        var fileName = fileId;
        foreach (var kv in stat.MetaData)
            if (kv.Key.EndsWith("filename", StringComparison.OrdinalIgnoreCase))
                fileName = kv.Value;

        return new FileObject
        {
            Content = ms.ToArray(),
            ContentType = stat.ContentType,
            FileName = fileName
        };
    }

    private async Task EnsureBucketAsync(CancellationToken ct)
    {
        var exists = await _client.BucketExistsAsync(
            new BucketExistsArgs().WithBucket(_options.Bucket), ct);
        if (!exists)
            await _client.MakeBucketAsync(new MakeBucketArgs().WithBucket(_options.Bucket), ct);
    }
}
