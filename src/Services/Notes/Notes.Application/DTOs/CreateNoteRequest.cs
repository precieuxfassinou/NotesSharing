namespace Notes.Application.DTOs;

public record CreateNoteRequest(string Title, string Subject, string Description, Guid AuthorId, string? FileId = null);
