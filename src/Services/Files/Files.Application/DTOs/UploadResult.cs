namespace Files.Application.DTOs;

public class UploadResult
{
    public string FileId { get; set; } = null!;
    public string FileName { get; set; } = null!;
    public long Size { get; set; }
}
