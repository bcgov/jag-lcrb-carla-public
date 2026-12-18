using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Portal.Platform.Data;

namespace Portal.Integrations.Dataverse.Caching;

// shortcut: memory of this pod only, so a clear reaches one pod; move to a shared cache if pods must agree at once.
internal sealed class ReferenceCache(IOptions<DataverseOptions> options, TimeProvider time)
    : IReferenceCache
{
    private readonly ConcurrentDictionary<string, Entry> entries = new();

    // The load is shared by all callers of a key, so it gets no caller token; each caller can still stop waiting.
    public async Task<T> GetAsync<T>(
        string key,
        Func<Task<T>> load,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        var entry = entries.AddOrUpdate(
            key,
            _ => New(),
            (_, current) => current.Expires > now && !Failed(current) ? current : New()
        );
        try
        {
            return (T)await entry.Value.Value.WaitAsync(cancellationToken);
        }
        // Drop a shared load that failed or was cancelled itself; a caller that only stopped waiting keeps it.
        catch when (entry.Value.Value.IsFaulted || entry.Value.Value.IsCanceled)
        {
            entries.TryRemove(KeyValuePair.Create(key, entry));
            throw;
        }

        Entry New()
        {
            RemoveExpired(now);
            return new(
                now.AddMinutes(options.Value.CacheMinutes),
                new Lazy<Task<object>>(async () => (await load())!)
            );
        }
    }

    public void Clear() => entries.Clear();

    internal int Count => entries.Count;

    private void RemoveExpired(DateTimeOffset now)
    {
        foreach (var pair in entries.Where(pair => pair.Value.Expires <= now))
        {
            entries.TryRemove(pair);
        }
    }

    // A load that ended in failure while no caller waited is replaced, not served.
    private static bool Failed(Entry entry) =>
        entry.Value.IsValueCreated
        && entry.Value.Value is { IsFaulted: true } or { IsCanceled: true };

    private sealed record Entry(DateTimeOffset Expires, Lazy<Task<object>> Value);
}
