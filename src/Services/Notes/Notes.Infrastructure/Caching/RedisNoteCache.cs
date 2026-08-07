using System.Text.Json;
using Notes.Application.DTOs;
using Notes.Application.Interfaces;
using StackExchange.Redis;

namespace Notes.Infrastructure.Caching;

public class RedisNoteCache : INoteCache
{
    private const string NotesAllKey = "notes:all";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly IConnectionMultiplexer _redis;

    public RedisNoteCache(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<IReadOnlyList<NoteResponse>?> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var value = await db.StringGetAsync(NotesAllKey);

        if (value.IsNullOrEmpty)
            return null;

        return JsonSerializer.Deserialize<List<NoteResponse>>((string)value!);
    }

    public async Task SetAllAsync(IReadOnlyList<NoteResponse> notes, CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        var json = JsonSerializer.Serialize(notes);
        await db.StringSetAsync(NotesAllKey, json, CacheDuration);
    }

    public async Task InvalidateAllAsync(CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
        await db.KeyDeleteAsync(NotesAllKey);
    }
}