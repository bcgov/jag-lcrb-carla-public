using Azure.Storage.Blobs;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AzureBlobStorage.Tests;

public class AzureBlobStorageOptionsTests
{
    [Fact]
    public void ResolutionFailsWhenAzureIsNotConfigured()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILogger<AzureBlobStorageService>>(NullLogger<AzureBlobStorageService>.Instance);
        services.AddAzureBlobStorage(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<BlobServiceClient>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid-Name")]
    public async Task HostFailsToStartWhenContainerNameIsMissingOrInvalid(string? containerName)
    {
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ContainerName"] = containerName,
            ["AzureBlobStorage:ConnectionString"] = "UseDevelopmentStorage=true"
        });

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());

        Assert.Contains(exception.Failures, failure => failure.Contains("AzureBlobStorage:ContainerName"));
    }

    [Fact]
    public async Task HostFailsToStartWhenAzureEndpointIsMissing()
    {
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ContainerName"] = "documents"
        });

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());

        Assert.Contains(exception.Failures, failure => failure.Contains("ConnectionString or an HTTPS ServiceUri"));
    }

    [Fact]
    public async Task HostFailsToStartWhenOptionalSettingIsInvalid()
    {
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ContainerName"] = "documents",
            ["AzureBlobStorage:ConnectionString"] = "UseDevelopmentStorage=true",
            ["AzureBlobStorage:MaxRetries"] = "-1"
        });

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());

        Assert.Contains(exception.Failures, failure => failure.Contains("AzureBlobStorage:MaxRetries"));
    }

    [Theory]
    [InlineData("AzureBlobStorage:ConnectionString", "UseDevelopmentStorage=true")]
    [InlineData("AzureBlobStorage:ServiceUri", "https://example.blob.core.windows.net/")]
    public async Task HostStartsWithValidAzureConfiguration(string key, string value)
    {
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ContainerName"] = "documents",
            [key] = value
        });

        await host.StartAsync();
        await host.StopAsync();
    }

    private static IHost CreateHost(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return Host.CreateDefaultBuilder()
            .ConfigureServices(services => services.AddAzureBlobStorage(configuration))
            .Build();
    }

    [Fact]
    public void BindingAndResolutionCreateSingletonsWithoutNetworkAccess()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ConnectionString"] = "UseDevelopmentStorage=true",
            ["AzureBlobStorage:ServiceUri"] = "https://unused.invalid/",
            ["AzureBlobStorage:ContainerName"] = "test-documents",
            ["AzureBlobStorage:MaxRetries"] = "2",
            ["AzureBlobStorage:EnsureContainerExists"] = "true"
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<ILogger<AzureBlobStorageService>>(NullLogger<AzureBlobStorageService>.Instance);
        services.AddAzureBlobStorage(config);
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value;
        Assert.Equal("test-documents", options.ContainerName);
        Assert.Equal(2, options.MaxRetries);
        Assert.True(options.EnsureContainerExists);
        var client = provider.GetRequiredService<BlobServiceClient>();
        Assert.True(client.Uri.IsLoopback);
        Assert.Same(client, provider.GetRequiredService<BlobServiceClient>());
        Assert.Same(provider.GetRequiredService<IAzureBlobStorageService>(), provider.GetRequiredService<IAzureBlobStorageService>());
    }

    [Fact]
    public void ServiceUriUsesIdentityWithoutAcquiringATokenAtResolution()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ServiceUri"] = "https://example.blob.core.windows.net/",
            ["AzureBlobStorage:ContainerName"] = "test-documents"
        }).Build();
        var services = new ServiceCollection().AddAzureBlobStorage(config);
        using var provider = services.BuildServiceProvider();
        Assert.Equal(new Uri("https://example.blob.core.windows.net/"), provider.GetRequiredService<BlobServiceClient>().Uri);
    }

    [Theory]
    [InlineData("", "https://example.blob.core.windows.net/", 3, 128, 260)]
    [InlineData("AContainer", "https://example.blob.core.windows.net/", 3, 128, 260)]
    [InlineData("two--hyphens", "https://example.blob.core.windows.net/", 3, 128, 260)]
    [InlineData("documents", "http://example.blob.core.windows.net/", 3, 128, 260)]
    [InlineData("documents", "https://example.blob.core.windows.net/?sig=secret", 3, 128, 260)]
    [InlineData("documents", "https://example.blob.core.windows.net/", -1, 128, 260)]
    [InlineData("documents", "https://example.blob.core.windows.net/", 3, 129, 260)]
    [InlineData("documents", "https://example.blob.core.windows.net/", 3, 128, 261)]
    public void InvalidConfigurationFailsExplicitly(string container, string uri, int retries, int segment, int total)
    {
        var result = new AzureBlobStorageOptionsValidator().Validate(null, new AzureBlobStorageOptions
        {
            ContainerName = container, ServiceUri = uri, MaxRetries = retries, MaxSegmentLength = segment, MaxTotalLength = total
        });
        Assert.True(result.Failed);
        Assert.NotEmpty(result.Failures);
    }
}
