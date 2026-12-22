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
using Moq;
using Xunit;

namespace AzureBlobStorage.Tests;

public class AzureBlobStorageOptionsTests
{
    [Fact]
    public void ResolutionFailsWhenAzureIsNotConfigured()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ILogger<AzureBlobStorageService>>(NullLogger<AzureBlobStorageService>.Instance);
        services.AddAzureBlobStorage(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<BlobServiceClient>());
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(true, "")]
    [InlineData(true, "   ")]
    public async Task HostLogsAndUsesDefaultWhenContainerNameIsMissing(bool includeKey, string? containerName)
    {
        var settings = new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ConnectionString"] = "UseDevelopmentStorage=true"
        };
        if (includeKey)
        {
            settings["AzureBlobStorage:ContainerName"] = containerName;
        }
        var logger = new Mock<ILogger<AzureBlobStorageOptions>>();
        var client = new Mock<BlobServiceClient>();
        client.Setup(c => c.GetBlobContainerClient("documents")).Returns(new Mock<BlobContainerClient>().Object);
        using var host = CreateHost(settings, logger.Object, client.Object);

        await host.StartAsync();

        logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains("AzureBlobStorage:ContainerName") && state.ToString()!.Contains("documents")),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
        Assert.Equal("documents", host.Services.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value.ContainerName);
        host.Services.GetRequiredService<IAzureBlobStorageService>();
        client.Verify(c => c.GetBlobContainerClient("documents"), Times.Once);
        await host.StopAsync();
    }

    [Theory]
    [InlineData("Invalid-Name")]
    [InlineData("two--hyphens")]
    public async Task HostFailsToStartWhenContainerNameIsInvalid(string containerName)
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
        var logger = new Mock<ILogger<AzureBlobStorageOptions>>();
        using var host = CreateHost(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ContainerName"] = "custom-documents",
            [key] = value
        }, logger.Object);

        await host.StartAsync();
        Assert.Equal("custom-documents", host.Services.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value.ContainerName);
        logger.Verify(l => l.Log(LogLevel.Error, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
        await host.StopAsync();
    }

    private static IHost CreateHost(Dictionary<string, string?> settings,
        ILogger<AzureBlobStorageOptions>? logger = null, BlobServiceClient? client = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return Host.CreateDefaultBuilder()
            .ConfigureServices(services =>
            {
                if (logger != null) services.AddSingleton(logger);
                if (client != null) services.AddSingleton(client);
                services.AddAzureBlobStorage(configuration);
            })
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
        services.AddLogging();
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
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAzureBlobStorage(config);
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
