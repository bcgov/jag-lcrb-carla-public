using Microsoft.Extensions.Options;
using Portal.Integrations.Dataverse;
using Portal.Integrations.Dataverse.Caching;

namespace Portal.UnitTests.Dataverse;

public class ReferenceCacheTests
{
    private readonly ManualTime time = new();

    private ReferenceCache Cache() => new(Options.Create(new DataverseOptions()), time);

    [Fact]
    public async Task Expired_entries_are_removed_when_a_new_entry_is_added()
    {
        var cache = Cache();
        await cache.GetAsync("a", () => Task.FromResult(1), CancellationToken.None);
        await cache.GetAsync("b", () => Task.FromResult(2), CancellationToken.None);

        time.Now = time.Now.AddMinutes(61);
        await cache.GetAsync("c", () => Task.FromResult(3), CancellationToken.None);

        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public async Task One_caller_stopping_does_not_stop_the_shared_load()
    {
        var cache = Cache();
        var load = new TaskCompletionSource<int>();
        using var first = new CancellationTokenSource();
        var firstWait = cache.GetAsync("key", () => load.Task, first.Token);
        var secondWait = cache.GetAsync("key", () => Task.FromResult(0), CancellationToken.None);

        await first.CancelAsync();
        load.SetResult(42);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => firstWait);
        Assert.Equal(42, await secondWait);
        Assert.Equal(
            42,
            await cache.GetAsync("key", () => Task.FromResult(0), CancellationToken.None)
        );
    }

    [Fact]
    public async Task Shared_load_that_was_cancelled_itself_is_not_kept()
    {
        var cache = Cache();
        await Assert.ThrowsAsync<TaskCanceledException>(() =>
            cache.GetAsync<int>(
                "key",
                () => throw new TaskCanceledException(),
                CancellationToken.None
            )
        );

        Assert.Equal(
            7,
            await cache.GetAsync("key", () => Task.FromResult(7), CancellationToken.None)
        );
    }

    [Fact]
    public async Task Load_that_failed_after_its_caller_stopped_waiting_is_not_served()
    {
        var cache = Cache();
        var load = new TaskCompletionSource<int>();
        using var stop = new CancellationTokenSource();
        var wait = cache.GetAsync("key", () => load.Task, stop.Token);
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);

        load.SetException(new TimeoutException());

        Assert.Equal(
            7,
            await cache.GetAsync("key", () => Task.FromResult(7), CancellationToken.None)
        );
    }
}
