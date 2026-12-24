using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Portal.Platform.Features;

namespace Portal.ReferenceData.Endpoints;

internal static class FeatureEndpoints
{
    public static IEndpointRouteBuilder MapFeatureEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/features", GetFeatures).WithTags("Features").AllowAnonymous();
        return endpoints;
    }

    private static async Task<Ok<FeatureFlagsResponse>> GetFeatures(IFeatureFlags flags) =>
        TypedResults.Ok(new FeatureFlagsResponse(await flags.IsOnAsync(FeatureFlags.AiAssistant)));
}

// One field for each flag, so the generated frontend client knows every flag by name.
internal sealed record FeatureFlagsResponse(bool AiAssistant);
