using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace Portal.ContractTests.OpenApi;

internal static class Contract
{
    public static string FilePath { get; } =
        Path.Combine(BackendRoot(), "..", "contracts", "portal-api-v1.json");

    public static async Task<string> GenerateAsync(
        IServiceProvider services,
        CancellationToken cancellationToken
    )
    {
        var document = await services
            .GetRequiredKeyedService<IOpenApiDocumentProvider>("v1")
            .GetOpenApiDocumentAsync(cancellationToken);
        var json = await document.SerializeAsJsonAsync(
            OpenApiSpecVersion.OpenApi3_1,
            cancellationToken
        );
        return json + "\n";
    }

    private static string BackendRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Portal.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("No Portal.slnx found.");
        }

        return folder.FullName;
    }
}
