using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Portal.Platform.Data;

namespace Portal.ReferenceData.Endpoints;

internal static class CacheEndpoints
{
    public const string ClearPath = "/internal/reference-data/cache/clear";

    public const string ManagementPortKey = "MANAGEMENT_PORT";

    // Answers only on the management port, which no Service, route or proxy exposes.
    public static IEndpointRouteBuilder MapCacheEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var configuration = endpoints.ServiceProvider.GetRequiredService<IConfiguration>();
        if (!int.TryParse(configuration[ManagementPortKey], out var managementPort))
        {
            return endpoints;
        }

        endpoints
            .MapPost(ClearPath, (IReferenceCache cache) =>
            {
                cache.Clear();
                return Results.NoContent();
            })
            .ExcludeFromDescription()
            // The local port of the connection, not the Host header, which a caller can set.
            .AddEndpointFilter(
                (context, next) =>
                    context.HttpContext.Connection.LocalPort == managementPort
                        ? next(context)
                        : ValueTask.FromResult<object?>(Results.NotFound())
            );
        return endpoints;
    }
}
