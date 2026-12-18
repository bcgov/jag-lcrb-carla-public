using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.PowerPlatform.Dataverse.Client;
using Portal.Integrations.Dataverse.Resilience;

namespace Portal.Integrations.Dataverse;

// shortcut: own ServiceClient from the shared DYNAMICS_* settings, until the backend references the integration library; then take the library client.
internal sealed class DataverseConnection
{
    private readonly Lazy<IOrganizationServiceAsync2>? service;

    public DataverseConnection(IConfiguration configuration, IOptions<DataverseOptions> options)
    {
        var url = Value(configuration, "DYNAMICS_NATIVE_ODATA_URI")
            ?? Value(configuration, "DYNAMICS_ODATA_URI");
        var tenantId = Value(configuration, "DYNAMICS_AAD_TENANT_ID");
        var clientId = Value(configuration, "DYNAMICS_APP_REG_CLIENT_ID");
        var clientSecret = Value(configuration, "DYNAMICS_APP_REG_CLIENT_KEY");
        if (url is null || tenantId is null || clientId is null || clientSecret is null)
        {
            return;
        }

        service = new Lazy<IOrganizationServiceAsync2>(() =>
        {
            var org = new Uri(url);
            var client = new ServiceClient(
                $"AuthType=ClientSecret;Url={org.Scheme}://{org.Host};ClientId={clientId};ClientSecret={clientSecret};TenantId={tenantId};"
            );
            RetrySettings.Apply(client, options.Value);
            return client;
        });
    }

    internal DataverseConnection(IOrganizationServiceAsync2 service) =>
        this.service = new Lazy<IOrganizationServiceAsync2>(service);

    public bool IsConfigured => service is not null;

    public IOrganizationServiceAsync2 Service =>
        service?.Value ?? throw new InvalidOperationException("Dataverse is not configured");

    public bool IsReady => Service is not ServiceClient client || client.IsReady;

    private static string? Value(IConfiguration configuration, string key) =>
        string.IsNullOrWhiteSpace(configuration[key]) ? null : configuration[key];
}
