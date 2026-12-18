using System.Diagnostics;
using System.ServiceModel;
using Microsoft.Extensions.Logging;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;

namespace Portal.Integrations.Dataverse.Resilience;

// The one path for every Dataverse call; logs operation, table and time, never IDs or values.
internal sealed class DataverseCalls(DataverseConnection connection, ILogger<DataverseCalls> logger)
{
    public const string Dependency = "dataverse";

    public async Task<T> RunAsync<T>(
        string operation,
        string table,
        Func<IOrganizationServiceAsync2, CancellationToken, Task<T>> call,
        CancellationToken cancellationToken
    )
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            // Inside the try, so a failed connection is logged and timed like a failed call.
            var result = await call(connection.Service, cancellationToken);
            logger.LogInformation(
                "Outbound {Dependency} {Operation} {Table} responded in {ElapsedMs:0.0} ms",
                Dependency,
                operation,
                table,
                Stopwatch.GetElapsedTime(start).TotalMilliseconds
            );
            return result;
        }
        catch (Exception error)
        {
            logger.LogWarning(
                "Outbound {Dependency} {Operation} {Table} failed with {ErrorType} in {ElapsedMs:0.0} ms",
                Dependency,
                operation,
                table,
                error is FaultException<OrganizationServiceFault>
                    ? nameof(OrganizationServiceFault)
                    : error.GetType().Name,
                Stopwatch.GetElapsedTime(start).TotalMilliseconds
            );
            throw;
        }
    }
}
