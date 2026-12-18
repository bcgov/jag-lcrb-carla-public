using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Portal.Platform.Data;

namespace Portal.ReferenceData.Endpoints;

internal static class CacheEndpoints
{
    // Not under /api/, so the frontend proxy never passes it; reach it in the cluster only.
    public const string ClearPath = "/internal/reference-data/cache/clear";

    public static IEndpointRouteBuilder MapCacheEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(ClearPath, (IReferenceCache cache) =>
        {
            cache.Clear();
            return Results.NoContent();
        });
        return endpoints;
    }
}
