using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portal.Platform.Data;

namespace Portal.IntegrationTests.Dataverse;

public class CacheEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string ClearPath = "/internal/reference-data/cache/clear";
    private const int ManagementPort = 8081;

    [Fact]
    public async Task Clear_on_the_management_port_returns_204_and_clears_the_cache()
    {
        var cache = new CountingCache();

        var response = await Post(Client(cache, localPort: ManagementPort));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, cache.Clears);
    }

    [Fact]
    public async Task Clear_on_the_service_port_is_not_found()
    {
        var cache = new CountingCache();

        var response = await Post(Client(cache, localPort: 8080));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, cache.Clears);
    }

    [Fact]
    public async Task Clear_is_not_mapped_without_a_management_port()
    {
        var cache = new CountingCache();
        var client = factory
            .WithWebHostBuilder(host =>
                host.ConfigureServices(services => services.AddSingleton<IReferenceCache>(cache))
            )
            .CreateClient();

        var response = await Post(client);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, cache.Clears);
    }

    [Fact]
    public async Task Clear_accepts_post_only()
    {
        var response = await Client(new CountingCache(), localPort: ManagementPort)
            .GetAsync(ClearPath, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    private HttpClient Client(CountingCache cache, int localPort) =>
        factory
            .WithWebHostBuilder(host =>
                host.UseSetting("MANAGEMENT_PORT", ManagementPort.ToString())
                    .ConfigureServices(services =>
                    {
                        services.AddSingleton<IReferenceCache>(cache);
                        services.AddSingleton<IStartupFilter>(new LocalPortFilter(localPort));
                    })
            )
            .CreateClient();

    private static Task<HttpResponseMessage> Post(HttpClient client) =>
        client.PostAsync(ClearPath, null, TestContext.Current.CancellationToken);

    // The test server has no real port, so this sets the port the request arrived on.
    private sealed class LocalPortFilter(int port) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                app.Use(
                    (context, nextMiddleware) =>
                    {
                        context.Connection.LocalPort = port;
                        return nextMiddleware(context);
                    }
                );
                next(app);
            };
    }

    private sealed class CountingCache : IReferenceCache
    {
        public int Clears { get; private set; }

        public void Clear() => Clears++;
    }
}
