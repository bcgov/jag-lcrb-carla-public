using Gov.Lclb.Cllb.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.PowerPlatform.Dataverse.Client;

namespace Portal.Integrations.Dataverse;

// Gives access to the connection of the shared library client; its own methods read all columns, so nothing here calls them.
internal sealed class SharedDataverseClient(IConfiguration configuration)
    : DataverseClient(configuration)
{
    public ServiceClient ServiceClient => _serviceClient;
}
