using Notes.Application.DTOs;

namespace Notes.Application.Services;

public interface INoteService
{
    Task<NoteResponse> CreateAsync(CreateNoteRequest request, CancellationToken cancellationToken = default);
    Task<NoteResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NoteResponse>> GetAllAsync(CancellationToken cancellationToken = default);
}