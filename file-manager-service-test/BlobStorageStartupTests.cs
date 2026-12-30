using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Gov.Lclb.Cllb.Services.FileManager;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace FileManagerService.Tests;

public class BlobStorageStartupTests
{
    [Fact]
    public async Task StartAsync_ExistingContainer_StartsHost()
    {
        var container = new Mock<BlobContainerClient>();
        container.Setup(client => client.ExistsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(true, Mock.Of<Response>()));
        var logger = new TestLogger();
        using var host = CreateHost(container, logger);

        await host.StartAsync();

        container.Verify(client => client.ExistsAsync(It.IsAny<CancellationToken>()), Times.Once);
        container.Verify(client => client.CreateIfNotExistsAsync(It.IsAny<PublicAccessType>(), It.IsAny<IDictionary<string, string>>(),
            It.IsAny<BlobContainerEncryptionScopeOptions>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyLog(logger, LogLevel.Information, "is accessible");
        await host.StopAsync();
    }

    [Fact]
    public async Task StartAsync_MissingContainer_FailsHostStartup()
    {
        var container = new Mock<BlobContainerClient>();
        container.Setup(client => client.ExistsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(false, Mock.Of<Response>()));
        var logger = new TestLogger();
        using var host = CreateHost(container, logger);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync());

        Assert.Contains("does not exist", exception.Message);
        VerifyLog(logger, LogLevel.Error, "container documents does not exist");
    }

    [Fact]
    public async Task StartAsync_StorageFailure_LogsAndRethrows()
    {
        var container = new Mock<BlobContainerClient>();
        container.Setup(client => client.ExistsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RequestFailedException(403, "Access denied", "AuthorizationFailure", null));
        var logger = new TestLogger();
        using var host = CreateHost(container, logger);

        var exception = await Assert.ThrowsAsync<RequestFailedException>(() => host.StartAsync());

        Assert.Equal(403, exception.Status);
        VerifyLog(logger, LogLevel.Error, "AuthorizationFailure");
    }

    [Fact]
    public async Task StartAsync_ConnectionFailure_LogsAndRethrows()
    {
        var container = new Mock<BlobContainerClient>();
        container.Setup(client => client.ExistsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new System.Net.Http.HttpRequestException("Connection refused"));
        var logger = new TestLogger();
        using var host = CreateHost(container, logger);

        await Assert.ThrowsAsync<System.Net.Http.HttpRequestException>(() => host.StartAsync());

        VerifyLog(logger, LogLevel.Error, "HttpRequestException");
    }

    [Fact]
    public async Task StartAsync_InvalidConfiguration_LogsAndFailsBeforeStorageCall()
    {
        var container = new Mock<BlobContainerClient>();
        var logger = new TestLogger();
        using var host = CreateHost(container, logger, containerName: "Invalid_Name");

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());

        container.Verify(client => client.ExistsAsync(It.IsAny<CancellationToken>()), Times.Never);
        VerifyLog(logger, LogLevel.Error, "ContainerName must be a valid");
    }

    [Fact]
    public async Task StartAsync_CreateEnabled_CreatesContainerBeforeStarting()
    {
        var container = new Mock<BlobContainerClient>();
        container.Setup(client => client.CreateIfNotExistsAsync(PublicAccessType.None, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue<BlobContainerInfo>(null, Mock.Of<Response>()));
        var logger = new TestLogger();
        using var host = CreateHost(container, logger, createContainer: true);

        await host.StartAsync();

        container.Verify(client => client.CreateIfNotExistsAsync(PublicAccessType.None, null, null, It.IsAny<CancellationToken>()), Times.Once);
        await host.StopAsync();
    }

    private static IHost CreateHost(Mock<BlobContainerClient> container, TestLogger logger,
        string containerName = "documents", bool createContainer = false)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["AzureBlobStorage:ConnectionString"] = "UseDevelopmentStorage=true",
            ["AzureBlobStorage:ContainerName"] = containerName,
            ["AzureBlobStorage:EnsureContainerExists"] = createContainer.ToString()
        }).Build();
        var blobServiceClient = new Mock<BlobServiceClient>();
        blobServiceClient.Setup(client => client.GetBlobContainerClient(containerName)).Returns(container.Object);

        return new HostBuilder().ConfigureServices(services =>
        {
            new Startup(configuration).ConfigureServices(services);
            services.AddSingleton(blobServiceClient.Object);
            services.AddSingleton<ILogger<BlobStorageStartupService>>(logger);
        }).Build();
    }

    private static void VerifyLog(TestLogger logger, LogLevel level, string message)
    {
        Assert.Contains(logger.Entries, entry => entry.Level == level && entry.Message.Contains(message));
    }

    private sealed class TestLogger : ILogger<BlobStorageStartupService>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = new();

        public IDisposable BeginScope<TState>(TState state) => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception,
            Func<TState, Exception, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
    }
}
