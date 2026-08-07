using Notes.Application.DTOs;
using Notes.Application.Interfaces;
using Notes.Domain.Entities;

namespace Notes.Application.Services;

public class NoteService : INoteService
{
    private readonly INoteRepository _repository;
    private readonly INoteCache _cache;

    public NoteService(INoteRepository repository, INoteCache cache)
    {
        _repository = repository;
        _cache = cache;
    }

    public async Task<NoteResponse> CreateAsync(CreateNoteRequest request, CancellationToken cancellationToken = default)
    {
        var note = Note.Create(request.Title, request.Subject, request.Description, request.AuthorId, request.FileId);
        await _repository.AddAsync(note, cancellationToken);
        await _cache.InvalidateAllAsync(cancellationToken);
        return ToResponse(note);
    }

    public async Task<NoteResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var note = await _repository.GetByIdAsync(id, cancellationToken);
        return note is null ? null : ToResponse(note);
    }

    public async Task<IReadOnlyList<NoteResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var cached = await _cache.GetAllAsync(cancellationToken);
        if (cached is not null)
            return cached;

        var notes = await _repository.GetAllAsync(cancellationToken);
        var response = notes.Select(ToResponse).ToList();
        await _cache.SetAllAsync(response, cancellationToken);
        return response;
    }

    private static NoteResponse ToResponse(Note note) =>
        new(note.Id, note.Title, note.Subject, note.Description, note.AuthorId, note.CreatedAt, note.FileId);
}