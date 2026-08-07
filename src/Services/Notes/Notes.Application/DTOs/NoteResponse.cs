namespace Notes.Application.DTOs;

public record NoteResponse(Guid Id, string Title, string Subject, string Description, Guid AuthorId, DateTime CreatedAt, string? FileId);
