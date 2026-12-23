using Portal.Accounts;
using Portal.Applications;
using Portal.Assistant;
using Portal.Host.Configuration;
using Portal.Host.HealthChecks;
using Portal.Host.Http;
using Portal.Host.Observability;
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
        .AddPortalHealthChecks()
        .AddPortalHttp();

    var app = builder.Build();

    app.UsePortalHttp();
    app.UsePortalObservability();

    app.MapPortalHealthChecks();
    app.MapAccountsEndpoints();
    app.MapApplicationsEndpoints();
    app.MapAssistantEndpoints();
    app.MapIdentityEndpoints();
    app.MapLegalEntityEndpoints();
    app.MapLicencesEndpoints();
    app.MapPartnersEndpoints();
    app.MapReferenceDataEndpoints();
    app.MapSpecialEventsEndpoints();
    app.MapStaffEndpoints();

    app.Run();
}
catch (Exception error) when (error is not HostAbortedException)
{
    startupLogger.Fatal(error, "Host stopped unexpectedly");
    throw;
}

public partial class Program;
