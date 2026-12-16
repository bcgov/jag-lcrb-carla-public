using Serilog.Core;
using Serilog.Events;

namespace Portal.Host.Observability;

// ASP.NET Core adds the raw request path to each line; it can hold IDs, so it is removed.
internal sealed class RawPathRemover : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory) =>
        logEvent.RemovePropertyIfPresent("RequestPath");
}
