namespace Notes.Domain.Entities;

public class Note
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string Subject { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public Guid AuthorId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    // Référence optionnelle vers la fiche stockée dans Files.Api (MinIO)
    public string? FileId { get; private set; }

    private Note() { }

    public static Note Create(string title, string subject, string description, Guid authorId, string? fileId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Le titre ne peut pas être vide.", nameof(title));

        if (string.IsNullOrWhiteSpace(subject))
            throw new ArgumentException("La matière ne peut pas être vide.", nameof(subject));

        return new Note
        {
            Id = Guid.NewGuid(),
            Title = title,
            Subject = subject,
            Description = description ?? string.Empty,
            AuthorId = authorId,
            CreatedAt = DateTime.UtcNow,
            FileId = string.IsNullOrWhiteSpace(fileId) ? null : fileId
        };
    }
}