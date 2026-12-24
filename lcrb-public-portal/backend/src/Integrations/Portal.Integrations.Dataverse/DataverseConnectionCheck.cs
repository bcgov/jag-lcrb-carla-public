using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Portal.Integrations.Dataverse;

// Local runs and tests have no tier, and start without Dataverse.
internal sealed class DataverseConnectionCheck(IConfiguration configuration)
    : IValidateOptions<DataverseOptions>
{
    public ValidateOptionsResult Validate(string? name, DataverseOptions options)
    {
        if (string.IsNullOrWhiteSpace(configuration["DEPLOYMENT_TIER"]))
        {
            return ValidateOptionsResult.Success;
        }

        var missing = new[]
        {
            ("DYNAMICS_NATIVE_ODATA_URI (or DYNAMICS_ODATA_URI)", options.Url),
            ("DYNAMICS_AAD_TENANT_ID", options.TenantId),
            ("DYNAMICS_APP_REG_CLIENT_ID", options.ClientId),
            ("DYNAMICS_APP_REG_CLIENT_KEY", options.ClientKey),
        }
            .Where(setting => string.IsNullOrWhiteSpace(setting.Item2))
            .Select(setting => setting.Item1)
            .ToList();
        if (missing.Count > 0)
        {
            return ValidateOptionsResult.Fail(
                $"Missing required settings: {string.Join(", ", missing)}"
            );
        }

        return
            Uri.TryCreate(options.Url, UriKind.Absolute, out var url)
            && url.Scheme == Uri.UriSchemeHttps
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                "DYNAMICS_NATIVE_ODATA_URI (or DYNAMICS_ODATA_URI) must be an https address"
            );
    }
}
