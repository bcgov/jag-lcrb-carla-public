using Portal.Accounts;
using Portal.Applications;
using Portal.Assistant;
using Portal.Host.Configuration;
using Portal.Host.HealthChecks;
using Portal.Host.Http;
using Portal.Host.Observability;
using Portal.Host.OpenApi;
using Portal.Identity;
using Portal.Integrations.Dataverse;
using Portal.Integrations.Documents;
using Portal.Integrations.Geocoding;
using Portal.Integrations.IdentityDirectory;
using Portal.Integrations.Notifications;
using Portal.Integrations.OneStop;
using Portal.Integrations.Payments;
using Portal.Integrations.Pdf;
using Portal.Integrations.Registries;
using Portal.LegalEntity;
using Portal.Licences;
using Portal.Partners;
using Portal.Platform.Features;
using Portal.ReferenceData;
using Portal.SpecialEvents;
using Portal.Staff;

// Before the builder, so a broken settings file is also logged in the same format.
using var startupLogger = ObservabilityExtensions.CreateStartupLogger(
    Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == Environments.Development
);

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Configuration.AddTierSettings(builder.Environment.ContentRootFileProvider);
    builder.AddPortalObservability();

    builder
        .Services.AddAccountsModule()
        .AddApplicationsModule()
        .AddAssistantModule()
        .AddIdentityModule()
        .AddLegalEntityModule()
        .AddLicencesModule()
        .AddPartnersModule()
        .AddReferenceDataModule()
        .AddSpecialEventsModule()
        .AddStaffModule()
        .AddDataverseIntegration()
        .AddDocumentsIntegration()
        .AddGeocodingIntegration()
        .AddIdentityDirectoryIntegration()
        .AddNotificationsIntegration()
        .AddOneStopIntegration()
        .AddPaymentsIntegration()
        .AddPdfIntegration()
        .AddRegistriesIntegration()
        .AddPortalFeatureFlags(builder.Configuration)
        .AddPortalHealthChecks()
        .AddPortalHttp()
        .AddPortalOpenApi();

    var app = builder.Build();

    app.UsePortalHttp();
    app.UsePortalObservability();
    // Goes before sign-in, so a disabled feature is a 404 for every caller.
    app.UseFeatureGate();

    app.MapPortalHealthChecks();
    app.MapReferenceDataInternalEndpoints();

    var v1 = app.MapGroup($"/{OpenApiSetup.Version}");
    v1.MapAccountsEndpoints();
    v1.MapApplicationsEndpoints();
    v1.MapAssistantEndpoints();
    v1.MapIdentityEndpoints();
    v1.MapLegalEntityEndpoints();
    v1.MapLicencesEndpoints();
    v1.MapPartnersEndpoints();
    v1.MapReferenceDataEndpoints();
    v1.MapSpecialEventsEndpoints();
    v1.MapStaffEndpoints();

    app.Run();
}
catch (Exception error) when (error is not HostAbortedException)
{
    startupLogger.Fatal(error, "Host stopped unexpectedly");
    throw;
}

public partial class Program;
