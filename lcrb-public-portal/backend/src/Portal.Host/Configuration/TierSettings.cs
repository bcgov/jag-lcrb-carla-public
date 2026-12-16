using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;

namespace Portal.Host.Configuration;

internal static class TierSettings
{
    // OpenShift sets ASPNETCORE_ENVIRONMENT to Production everywhere; DEPLOYMENT_TIER tells the tiers apart.
    public static void AddTierSettings(this ConfigurationManager configuration, IFileProvider files)
    {
        var tier = configuration["DEPLOYMENT_TIER"];
        if (string.IsNullOrWhiteSpace(tier))
        {
            return;
        }

        // After the other appsettings files, so environment variables still win.
        var index = configuration
            .Sources.ToList()
            .FindLastIndex(source => source is JsonConfigurationSource);
        configuration.Sources.Insert(
            index + 1,
            new JsonConfigurationSource
            {
                Path = $"appsettings.{tier}.json",
                Optional = true,
                FileProvider = files,
            }
        );
    }
}
