using Microsoft.Extensions.DependencyInjection;

namespace Portal.Integrations.IdentityDirectory;

public static class IdentityDirectoryModule
{
    public static IServiceCollection AddIdentityDirectoryIntegration(
        this IServiceCollection services
    ) => services;
}
