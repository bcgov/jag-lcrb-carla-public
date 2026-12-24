using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Portal.Platform.Features;

public static class FeatureSetup
{
    private const string Section = "FeatureManagement";

    public static IServiceCollection AddPortalFeatureFlags(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        foreach (var flag in FeatureFlags.All)
        {
            var value = configuration[$"{Section}:{flag}"];
            // The library treats any other text as off, which hides a typing mistake.
            if (!string.IsNullOrEmpty(value) && !bool.TryParse(value, out _))
            {
                throw new InvalidOperationException($"{Section}__{flag} must be true or false");
            }
        }

        services.AddFeatureManagement();
        services.AddSingleton<IFeatureFlags, ConfiguredFlags>();
        return services;
    }

    // Every endpoint of the group or route answers 404 while the flag is off.
    public static TBuilder RequireFeature<TBuilder>(this TBuilder builder, string flag)
        where TBuilder : IEndpointConventionBuilder =>
        builder
            .WithMetadata(new RequiredFeature(flag))
            .ProducesProblem(StatusCodes.Status404NotFound);

    // A middleware and not an endpoint filter, because invalid JSON gives a 400 before the filters run.
    public static IApplicationBuilder UseFeatureGate(this IApplicationBuilder app) =>
        app.Use(
            async (context, next) =>
            {
                var features = context.RequestServices.GetRequiredService<IFeatureFlags>();
                foreach (
                    var required in context
                        .GetEndpoint()
                        ?.Metadata.GetOrderedMetadata<RequiredFeature>()
                        ?? []
                )
                {
                    if (!await features.IsOnAsync(required.Flag))
                    {
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        return;
                    }
                }

                await next(context);
            }
        );

    private sealed record RequiredFeature(string Flag);

    private sealed class ConfiguredFlags(IFeatureManager features) : IFeatureFlags
    {
        public Task<bool> IsOnAsync(string flag) => features.IsEnabledAsync(flag);
    }
}
