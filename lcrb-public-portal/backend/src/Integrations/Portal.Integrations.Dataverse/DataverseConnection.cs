using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.PowerPlatform.Dataverse.Client;
using Portal.Integrations.Dataverse.Resilience;

namespace Portal.Integrations.Dataverse;

// shortcut: own ServiceClient from the shared DYNAMICS_* settings, until the backend references the integration library; then take the library client.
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
        var url = Value(configuration, "DYNAMICS_NATIVE_ODATA_URI")
            ?? Value(configuration, "DYNAMICS_ODATA_URI");
        var tenantId = Value(configuration, "DYNAMICS_AAD_TENANT_ID");
        var clientId = Value(configuration, "DYNAMICS_APP_REG_CLIENT_ID");
        var clientSecret = Value(configuration, "DYNAMICS_APP_REG_CLIENT_KEY");
        if (url is null || tenantId is null || clientId is null || clientSecret is null)
        {
            return;
        }

        connect = () =>
        {
            var org = new Uri(url);
            var serviceClient = new ServiceClient(
                $"AuthType=ClientSecret;Url={org.Scheme}://{org.Host};ClientId={clientId};ClientSecret={clientSecret};TenantId={tenantId};"
            );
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

    private static string? Value(IConfiguration configuration, string key) =>
        string.IsNullOrWhiteSpace(configuration[key]) ? null : configuration[key];
}
