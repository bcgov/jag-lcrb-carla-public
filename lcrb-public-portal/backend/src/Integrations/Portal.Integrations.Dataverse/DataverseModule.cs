using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Portal.Integrations.Dataverse.Caching;
using Portal.Integrations.Dataverse.Repositories;
using Portal.Integrations.Dataverse.Resilience;
using Portal.Integrations.Dataverse.Writes;
using Portal.Platform.Data;

namespace Portal.Integrations.Dataverse;

public static class DataverseModule
{
    public static IServiceCollection AddDataverseIntegration(this IServiceCollection services)
    {
        services
            .AddOptions<DataverseOptions>()
            .BindConfiguration(DataverseOptions.Section)
            .Configure<IConfiguration>(
                (options, configuration) => options.ReadConnection(configuration)
            )
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DataverseOptions>, DataverseConnectionCheck>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<DataverseConnection>();
        services.AddSingleton<DataverseCalls>();
        services.AddSingleton<ReferenceCache>();
        services.AddSingleton<IReferenceCache>(provider =>
            provider.GetRequiredService<ReferenceCache>()
        );
        services.AddSingleton<RecordWrites>();
        services.AddSingleton<IRecordStore, RecordStore>();
        services.AddHealthChecks().AddCheck<DataverseHealthCheck>("dataverse", tags: ["ready"]);
        return services;
    }
}
