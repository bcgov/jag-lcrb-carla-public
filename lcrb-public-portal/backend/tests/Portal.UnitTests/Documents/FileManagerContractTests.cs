using Gov.Lclb.Cllb.Services.FileManager;
using Grpc.Net.Client;

namespace Portal.UnitTests.Documents;

public class FileManagerContractTests
{
    [Fact]
    public void Client_is_generated_from_the_shared_contract()
    {
        using var channel = GrpcChannel.ForAddress("http://localhost");
        var client = new FileManager.FileManagerClient(channel);

        Assert.NotNull(client);
        Assert.Superset(
            new HashSet<string>
            {
                "GetToken",
                "FolderFiles",
                "UploadFile",
                "DownloadFile",
                "DeleteFile",
                "EnsureFolderPath",
            },
            FileManager.Descriptor.Methods.Select(method => method.Name).ToHashSet()
        );
    }
}
