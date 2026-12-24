using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Portal.ReferenceData.Endpoints;

namespace Portal.ReferenceData;

public static class ReferenceDataModule
{
    public static IServiceCollection AddReferenceDataModule(this IServiceCollection services) =>
        services;

    public static IEndpointRouteBuilder MapReferenceDataEndpoints(
        this IEndpointRouteBuilder endpoints
    ) => endpoints.MapFeatureEndpoints();

    // Management port only, so outside the version path and the contract.
    public static IEndpointRouteBuilder MapReferenceDataInternalEndpoints(
        this IEndpointRouteBuilder endpoints
    ) => endpoints.MapCacheEndpoints();
}
