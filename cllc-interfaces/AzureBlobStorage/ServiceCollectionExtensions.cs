using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAzureBlobStorage(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<AzureBlobStorageOptions>()
            .Bind(configuration.GetSection(AzureBlobStorageOptions.SectionName))
            .Configure(options =>
            {
                var containerName = configuration["BLOB_CONTAINER_NAME"];
                if (containerName is not null)
                {
                    options.ContainerName = containerName;
                }
                else
                {
                    options.ContainerName = GetSetting(configuration, "ContainerName", "AZURE_BLOB_CONTAINER_NAME");
                }

                options.ServiceUri = GetSetting(configuration, "ServiceUri", "AZURE_BLOB_SERVICE_URI");
                options.TenantId = GetSetting(configuration, "TenantId", "AZURE_BLOB_TENANT_ID");
                options.ClientId = GetSetting(configuration, "ClientId", "AZURE_BLOB_CLIENT_ID");
                options.ClientSecret = GetSetting(configuration, "ClientSecret", "AZURE_BLOB_SECRET_VALUE");
            });
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AzureBlobStorageOptions>, AzureBlobStorageOptionsValidator>());
        services.TryAddSingleton<BlobServiceClient>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value;
            var clientOptions = new BlobClientOptions();
            clientOptions.Retry.Mode = RetryMode.Exponential;
            clientOptions.Retry.MaxRetries = options.MaxRetries;

            if (!string.IsNullOrWhiteSpace(options.ConnectionString))
            {
                return new BlobServiceClient(options.ConnectionString, clientOptions);
            }

            TokenCredential credential = !string.IsNullOrWhiteSpace(options.ClientSecret)
                ? new ClientSecretCredential(options.TenantId!, options.ClientId!, options.ClientSecret)
                : new DefaultAzureCredential();
            return new BlobServiceClient(new Uri(options.ServiceUri!), credential, clientOptions);
        });
        services.TryAddSingleton<IAzureBlobStorageService, AzureBlobStorageService>();

        return services;
    }

    private static string? GetSetting(IConfiguration configuration, string name, string alias)
    {
        var sectionKey = $"{AzureBlobStorageOptions.SectionName}:{name}";
        if (configuration is IConfigurationRoot root)
        {
            // Resolve aliases per provider, so environment variables can override appsettings regardless of spelling.
            foreach (var provider in root.Providers.Reverse())
            {
                if (provider.TryGet(alias, out var value) && !string.IsNullOrWhiteSpace(value))
                    return value;
                if (provider.TryGet(sectionKey, out value))
                    return value;
            }
            return null;
        }

        var aliasValue = configuration[alias];
        return !string.IsNullOrWhiteSpace(aliasValue) ? aliasValue : configuration[sectionKey];
    }
}
