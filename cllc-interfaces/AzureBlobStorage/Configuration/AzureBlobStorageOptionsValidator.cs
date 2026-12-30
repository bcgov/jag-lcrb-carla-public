using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;

public sealed class AzureBlobStorageOptionsValidator : IValidateOptions<AzureBlobStorageOptions>
{
    public ValidateOptionsResult Validate(string? name, AzureBlobStorageOptions options)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(options.ContainerName)
            || !Regex.IsMatch(options.ContainerName, "^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$")
            || options.ContainerName.Contains("--", StringComparison.Ordinal))
        {
            errors.Add("AzureBlobStorage:ContainerName must be a valid Azure container name (3-63 lowercase characters).");
        }
        if (string.IsNullOrWhiteSpace(options.ConnectionString)
            && (!Uri.TryCreate(options.ServiceUri, UriKind.Absolute, out var uri)
                || uri.Scheme != Uri.UriSchemeHttps || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo)))
        {
            errors.Add("AzureBlobStorage requires a ConnectionString or an HTTPS account ServiceUri without a path, credentials, query or fragment.");
        }
        var hasTenantId = !string.IsNullOrWhiteSpace(options.TenantId);
        var hasClientId = !string.IsNullOrWhiteSpace(options.ClientId);
        var hasClientSecret = !string.IsNullOrWhiteSpace(options.ClientSecret);
        if ((hasTenantId || hasClientId || hasClientSecret) && !(hasTenantId && hasClientId && hasClientSecret))
        {
            errors.Add("AzureBlobStorage requires TenantId, ClientId and ClientSecret together for client secret authentication.");
        }
        if (options.MaxRetries < 0)
        {
            errors.Add("AzureBlobStorage:MaxRetries must not be negative.");
        }
        if (options.MaxSegmentLength < 1 || options.MaxSegmentLength > 128)
        {
            errors.Add("AzureBlobStorage:MaxSegmentLength must be between 1 and 128.");
        }
        if (options.MaxTotalLength < 3 || options.MaxTotalLength > 260)
        {
            errors.Add("AzureBlobStorage:MaxTotalLength must be between 3 and 260.");
        }
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
