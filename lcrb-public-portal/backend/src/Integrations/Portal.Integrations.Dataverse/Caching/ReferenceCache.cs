using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Portal.Platform.Data;

namespace Portal.Integrations.Dataverse.Caching;

// shortcut: memory of this pod only, so a clear reaches one pod; move to a shared cache if pods must agree at once.
internal sealed class ReferenceCache(IOptions<DataverseOptions> options, TimeProvider time)
    : IReferenceCache
{
    private readonly ConcurrentDictionary<string, Entry> entries = new();

    public async Task<T> GetAsync<T>(string key, Func<Task<T>> load)
    {
        var now = time.GetUtcNow();
        var entry = entries.AddOrUpdate(
            key,
            _ => New(),
            (_, current) => current.Expires > now ? current : New()
        );
        try
        {
            return (T)await entry.Value.Value;
        }
        catch
        {
            entries.TryRemove(KeyValuePair.Create(key, entry));
            throw;
        }

        Entry New() =>
            new(
                now.AddMinutes(options.Value.CacheMinutes),
                new Lazy<Task<object>>(async () => (await load())!)
            );
    }

    public void Clear() => entries.Clear();

    private sealed record Entry(DateTimeOffset Expires, Lazy<Task<object>> Value);
}
