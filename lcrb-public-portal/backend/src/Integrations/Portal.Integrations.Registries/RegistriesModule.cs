using Microsoft.Extensions.DependencyInjection;

namespace Portal.Integrations.Registries;

public static class RegistriesModule
{
    public static IServiceCollection AddRegistriesIntegration(this IServiceCollection services) =>
        services;
}
