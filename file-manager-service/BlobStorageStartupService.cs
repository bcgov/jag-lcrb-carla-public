using System;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gov.Lclb.Cllb.Services.FileManager;

internal sealed class BlobStorageStartupService : IHostedService
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);
    private readonly IServiceProvider _services;
    private readonly ILogger<BlobStorageStartupService> _logger;

    public BlobStorageStartupService(IServiceProvider services, ILogger<BlobStorageStartupService> logger)
    {
        _services = services;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var options = _services.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value;
            var client = _services.GetRequiredService<BlobServiceClient>();
            var container = client.GetBlobContainerClient(options.ContainerName);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(StartupTimeout);

            if (options.EnsureContainerExists)
            {
                await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: timeout.Token);
            }
            else if (!await container.ExistsAsync(timeout.Token))
            {
                _logger.LogError("Azure Blob Storage container {ContainerName} does not exist", options.ContainerName);
                throw new InvalidOperationException($"Azure Blob Storage container '{options.ContainerName}' does not exist.");
            }

            _logger.LogInformation("Azure Blob Storage container {ContainerName} is accessible", options.ContainerName);
        }
        catch (OptionsValidationException ex)
        {
            _logger.LogError("Azure Blob Storage configuration is invalid: {Failures}", string.Join("; ", ex.Failures));
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogError("Azure Blob Storage startup check timed out after {TimeoutSeconds} seconds", StartupTimeout.TotalSeconds);
            throw;
        }
        catch (RequestFailedException ex)
        {
            _logger.LogError("Azure Blob Storage startup check failed with HTTP status {Status} and error code {ErrorCode}", ex.Status, ex.ErrorCode);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError("Azure Blob Storage startup check failed ({ExceptionType})", ex.GetType().Name);
            throw;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
