using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Portal.Integrations.Dataverse;
using Portal.Integrations.Dataverse.Caching;
using Portal.Integrations.Dataverse.Repositories;
using Portal.Integrations.Dataverse.Resilience;
using Portal.Integrations.Dataverse.Writes;

namespace Portal.UnitTests.Dataverse;

internal sealed class ManualTime : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}

internal sealed record LogEntry(
    LogLevel Level,
    string Message,
    IReadOnlyDictionary<string, object?> Values
);

internal sealed class ListLogger<T> : ILogger<T>
{
    public List<LogEntry> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    ) =>
        Entries.Add(
            new LogEntry(
                logLevel,
                formatter(state, exception),
                (state as IEnumerable<KeyValuePair<string, object?>>)?.ToDictionary() ?? []
            )
        );
}

// Builds the store over a fake service, the way the module registers it.
internal sealed class Store
{
    public Store(FakeOrganizationService? service = null, ILogger<DataverseCalls>? logger = null)
    {
        Service = service ?? new FakeOrganizationService();
        Cache = new ReferenceCache(Options.Create(new DataverseOptions()), Time);
        Calls = new DataverseCalls(
            new DataverseConnection(Service),
            logger ?? NullLogger<DataverseCalls>.Instance
        );
        Writes = new RecordWrites(Calls, Cache);
        Records = new RecordStore(Calls, Cache, Writes);
    }

    public FakeOrganizationService Service { get; }

    public ManualTime Time { get; } = new();

    public ReferenceCache Cache { get; }

    public DataverseCalls Calls { get; }

    public RecordWrites Writes { get; }

    public RecordStore Records { get; }
}
