using Azure;

namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage;

public sealed class AzureBlobStorageException : Exception
{
    public string Operation { get; }
    public int Status { get; }
    public string? ErrorCode { get; }

    public AzureBlobStorageException(string operation, RequestFailedException innerException)
        : base($"Blob storage operation '{operation}' failed (HTTP {innerException.Status}, {innerException.ErrorCode}).", innerException)
    {
        Operation = operation;
        Status = innerException.Status;
        ErrorCode = innerException.ErrorCode;
    }
}
