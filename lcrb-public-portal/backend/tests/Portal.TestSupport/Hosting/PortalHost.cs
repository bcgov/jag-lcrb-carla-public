using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Portal.Platform.Data;
using Portal.Platform.Features;
using Portal.TestSupport.Fakes;
using Portal.TestSupport.Users;

namespace Portal.TestSupport.Hosting;

// Starts the API in memory with the fakes. Use a new one for each test, because the fakes keep their data.
public sealed class PortalHost : WebApplicationFactory<Program>
{
    public FakeRecordStore Records { get; } = new();

    public FakeReferenceCache Cache { get; } = new();

    public FakeFeatureFlags Flags { get; } = new();

    public Action<IEndpointRouteBuilder>? Samples { get; init; }

    // CreateClient gives a client with no user.
    public HttpClient As(TestUser user)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestSignIn.Header, user.Id);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IRecordStore>(Records);
            services.AddSingleton<IReferenceCache>(Cache);
            services.AddSingleton<IFeatureFlags>(Flags);
            services
                .AddAuthentication(TestSignIn.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestSignIn>(TestSignIn.SchemeName, null);
            // The framework runs this check before the feature gate until the host has its own sign-in.
            services.AddAuthorization();
            if (Samples is not null)
            {
                services.AddSingleton<IStartupFilter>(new SampleEndpoints(Samples));
            }
        });
}
