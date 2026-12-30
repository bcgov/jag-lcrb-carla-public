using Azure.Storage.Blobs;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AzureBlobStorage.Tests;

public class AzureBlobStorageOptionsTests
{
    [Fact]
    public void RegistrationIsLazyWhenAzureIsNotConfigured()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILogger<AzureBlobStorageService>>(NullLogger<AzureBlobStorageService>.Instance);
        services.AddAzureBlobStorage(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<BlobServiceClient>());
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
    public void BlobContainerNameOverridesSectionConfiguration()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ServiceUri"] = "https://example.blob.core.windows.net/",
            ["AzureBlobStorage:ContainerName"] = "section-container",
            ["BLOB_CONTAINER_NAME"] = "environment-container"
        }).Build();
        using var provider = new ServiceCollection().AddAzureBlobStorage(config).BuildServiceProvider();

        Assert.Equal("environment-container", provider.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value.ContainerName);
    }

    [Fact]
    public void FlatBlobSettingsConfigureClientSecretAuthentication()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ServiceUri"] = "https://section.blob.core.windows.net/",
            ["AzureBlobStorage:ContainerName"] = "section-container",
            ["AZURE_BLOB_SERVICE_URI"] = "https://example.blob.core.windows.net/",
            ["AZURE_BLOB_CONTAINER_NAME"] = "test-documents",
            ["AZURE_BLOB_TENANT_ID"] = "test-tenant",
            ["AZURE_BLOB_CLIENT_ID"] = "test-client",
            ["AZURE_BLOB_SECRET_VALUE"] = "test-secret"
        }).Build();
        using var provider = new ServiceCollection().AddAzureBlobStorage(config).BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value;
        Assert.Equal("test-documents", options.ContainerName);
        Assert.Equal("test-tenant", options.TenantId);
        Assert.Equal("test-client", options.ClientId);
        Assert.Equal("test-secret", options.ClientSecret);
        Assert.Equal(new Uri("https://example.blob.core.windows.net/"), provider.GetRequiredService<BlobServiceClient>().Uri);
    }

    [Fact]
    public void HigherPrioritySectionSettingsOverrideLowerPriorityFlatSettings()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AZURE_BLOB_SERVICE_URI"] = "https://old.blob.core.windows.net/",
                ["AZURE_BLOB_CONTAINER_NAME"] = "old-container",
                ["AZURE_BLOB_CLIENT_ID"] = "old-client"
            })
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AzureBlobStorage:ServiceUri"] = "https://example.blob.core.windows.net/",
                ["AzureBlobStorage:ContainerName"] = "test-documents",
                ["AzureBlobStorage:TenantId"] = "test-tenant",
                ["AzureBlobStorage:ClientId"] = "test-client",
                ["AzureBlobStorage:ClientSecret"] = "test-secret"
            }).Build();
        using var provider = new ServiceCollection().AddAzureBlobStorage(config).BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value;
        Assert.Equal("test-documents", options.ContainerName);
        Assert.Equal("test-client", options.ClientId);
        Assert.Equal(new Uri("https://example.blob.core.windows.net/"), provider.GetRequiredService<BlobServiceClient>().Uri);
    }

    [Theory]
    [InlineData("tenant", null, null)]
    [InlineData(null, "client", null)]
    [InlineData(null, null, "secret")]
    [InlineData("tenant", "client", null)]
    [InlineData("tenant", null, "secret")]
    [InlineData(null, "client", "secret")]
    public void IncompleteClientCredentialsFailValidation(string? tenantId, string? clientId, string? clientSecret)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ServiceUri"] = "https://example.blob.core.windows.net/",
            ["AzureBlobStorage:ContainerName"] = "test-documents",
            ["AzureBlobStorage:TenantId"] = tenantId,
            ["AzureBlobStorage:ClientId"] = clientId,
            ["AzureBlobStorage:ClientSecret"] = clientSecret
        }).Build();
        using var provider = new ServiceCollection().AddAzureBlobStorage(config).BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<BlobServiceClient>());
        Assert.Contains("TenantId, ClientId and ClientSecret", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Invalid_Name")]
    public void InvalidBlobContainerNameOverrideFailsValidation(string containerName)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AzureBlobStorage:ServiceUri"] = "https://example.blob.core.windows.net/",
            ["AzureBlobStorage:ContainerName"] = "section-container",
            ["BLOB_CONTAINER_NAME"] = containerName
        }).Build();
        using var provider = new ServiceCollection().AddAzureBlobStorage(config).BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value);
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
    [InlineData("documents", "https://example.blob.core.windows.net/documents", 3, 128, 260)]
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
