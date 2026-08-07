using Notes.Application.DTOs;

namespace Notes.Application.Interfaces;

public interface INoteCache
{
    Task<IReadOnlyList<NoteResponse>?> GetAllAsync(CancellationToken cancellationToken = default);
    Task SetAllAsync(IReadOnlyList<NoteResponse> notes, CancellationToken cancellationToken = default);
    Task InvalidateAllAsync(CancellationToken cancellationToken = default);
}