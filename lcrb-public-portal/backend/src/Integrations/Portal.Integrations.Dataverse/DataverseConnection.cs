using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.PowerPlatform.Dataverse.Client;
using Portal.Integrations.Dataverse.Resilience;

namespace Portal.Integrations.Dataverse;

// The library client connects in its constructor, so it is made on first use and made again after a failed start.
internal sealed class DataverseConnection
{
    // A client that failed to start or is not ready is replaced at most this often.
    internal static readonly TimeSpan ReconnectInterval = TimeSpan.FromMinutes(1);

    private readonly Func<IOrganizationServiceAsync2>? connect;
    private readonly TimeProvider time;
    private readonly Lock gate = new();
    private IOrganizationServiceAsync2? client;
    private ExceptionDispatchInfo? lastError;
    private DateTimeOffset lastAttempt = DateTimeOffset.MinValue;

    public DataverseConnection(
        IConfiguration configuration,
        IOptions<DataverseOptions> options,
        TimeProvider time
    )
    {
        this.time = time;
        // The library client throws when a setting is missing.
        if (!options.Value.IsConfigured)
        {
            return;
        }

        connect = () =>
        {
            var serviceClient = new SharedDataverseClient(configuration).ServiceClient;
            RetrySettings.Apply(serviceClient, options.Value);
            return serviceClient;
        };
    }

    internal DataverseConnection(Func<IOrganizationServiceAsync2> connect, TimeProvider time)
    {
        this.connect = connect;
        this.time = time;
    }

    internal DataverseConnection(IOrganizationServiceAsync2 service)
        : this(() => service, TimeProvider.System) { }

    public bool IsConfigured => connect is not null;

    public IOrganizationServiceAsync2 Service
    {
        get
        {
            if (connect is null)
            {
                throw new InvalidOperationException("Dataverse is not configured");
            }

            lock (gate)
            {
                if (client is not null && Ready(client))
                {
                    return client;
                }

                var now = time.GetUtcNow();
                if (now - lastAttempt >= ReconnectInterval)
                {
                    lastAttempt = now;
                    (client as IDisposable)?.Dispose();
                    client = null;
                    lastError = null;
                    try
                    {
                        client = connect();
                    }
                    catch (Exception error)
                    {
                        lastError = ExceptionDispatchInfo.Capture(error);
                    }
                }

                lastError?.Throw();
                return client!;
            }
        }
    }

    public bool IsReady => Ready(Service);

    private static bool Ready(IOrganizationServiceAsync2 service) =>
        service is not ServiceClient serviceClient || serviceClient.IsReady;
}
