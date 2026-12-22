using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAzureBlobStorage(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(AzureBlobStorageOptions.SectionName);
        services.AddOptions<AzureBlobStorageOptions>()
            .Bind(section)
            .PostConfigure<ILogger<AzureBlobStorageOptions>>((options, logger) =>
            {
                if (string.IsNullOrWhiteSpace(section[nameof(AzureBlobStorageOptions.ContainerName)]))
                {
                    options.ContainerName = AzureBlobStorageOptions.DefaultContainerName;
                    logger.LogError("AzureBlobStorage:ContainerName is not configured; using default container {ContainerName}.", options.ContainerName);
                }
            })
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AzureBlobStorageOptions>, AzureBlobStorageOptionsValidator>());
        services.TryAddSingleton<BlobServiceClient>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value;
            var clientOptions = new BlobClientOptions();
            clientOptions.Retry.Mode = RetryMode.Exponential;
            clientOptions.Retry.MaxRetries = options.MaxRetries;
            return !string.IsNullOrWhiteSpace(options.ConnectionString)
                ? new BlobServiceClient(options.ConnectionString, clientOptions)
                : new BlobServiceClient(new Uri(options.ServiceUri!), new DefaultAzureCredential(), clientOptions);
        });
        services.TryAddSingleton<IAzureBlobStorageService, AzureBlobStorageService>();

        return services;
    }
}
