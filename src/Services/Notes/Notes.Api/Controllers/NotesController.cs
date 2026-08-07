using Microsoft.AspNetCore.Mvc;
using Notes.Application.DTOs;
using Notes.Application.Services;
using Microsoft.AspNetCore.Authorization;

namespace Notes.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotesController : ControllerBase
{
    private readonly INoteService _noteService;

    public NotesController(INoteService noteService)
    {
        _noteService = noteService;
    }

    [HttpPost]
    public async Task<ActionResult<NoteResponse>> Create([FromBody] CreateNoteRequest request, CancellationToken cancellationToken)
    {
        var note = await _noteService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = note.Id }, note);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<NoteResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var note = await _noteService.GetByIdAsync(id, cancellationToken);
        return note is null ? NotFound() : Ok(note);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<NoteResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var notes = await _noteService.GetAllAsync(cancellationToken);
        return Ok(notes);
    }
}